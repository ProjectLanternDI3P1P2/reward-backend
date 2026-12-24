using Microsoft.EntityFrameworkCore;
using Reward.Application.Features.RewardUseCase.GrantEnemyLoot;
using Reward.Domain.Enums;
using Reward.Domain.Exceptions;
using Reward.Domain.Services;
using Reward.Infrastructure.Persistence;
using RewardEntity = Reward.Domain.Entities.Reward;

namespace Reward.Infrastructure.Evidence;

/// <summary>One transactional draw per run and map element, shared by D04 and the historical RPC.</summary>
internal static class EnemySettlement
{
    private sealed record Receipt(
        Guid? Combat,
        Guid Table,
        string EnemyType,
        string[] Recipients,
        Guid[] Full
    );

    private static string[] Recipients(GrantEnemyLootCommand command) =>
        RewardEligibilityPolicy
            .GetEligibleParticipants(command.Participants)
            .Select(actor => $"{actor.HeroId:D}:{actor.PlayerId:D}")
            .Order(StringComparer.Ordinal)
            .ToArray();

    // Historical RPC grants predate the receipt. Their run and cause are durable
    // even when the old operation key itself contains no run identifier.
    private static IQueryable<RewardEntity> Grants(
        RewardDbContext db,
        GrantEnemyLootCommand command
    ) =>
        db
            .Rewards.AsNoTracking()
            .Where(r =>
                r.RunId == command.RunId
                && r.CauseId == command.EnemyId
                && r.Status == RewardStatus.Applied
                && (r.RewardSource.Name == "MONSTER" || r.RewardSource.Name == "BOSS")
                && r.Distribution != RewardDistribution.Individual
                && !r.RewardKey.Contains(":UNIQUE:")
            );

    public static async Task<bool> TryReserveAsync(
        RewardDbContext db,
        GrantEnemyLootCommand command,
        CancellationToken token
    )
    {
        if (db.Database.CurrentTransaction == null)
            throw new InvalidOperationException("Enemy loot requires the command transaction.");
        if (await Grants(db, command).AnyAsync(token))
            return false;
        // A concurrent producer must finish before the other path can replay the
        // committed result. Validation or persistence failures roll back this claim.
        return await db.Database.ExecuteSqlAsync(
                $"""
                INSERT INTO reward_enemy_settlement(run_id,enemy_id,combat_id,loot_table_id,enemy_type,recipients)
                VALUES ({command.RunId},{command.EnemyId},{command.CombatId},{command.LootTableId},
                        {command.EnemyType.ToCode()},{Recipients(command)})
                ON CONFLICT (run_id,enemy_id) DO NOTHING
                """,
                token
            ) == 1;
    }

    public static Task RecordFullBagsAsync(
        RewardDbContext db,
        GrantEnemyLootCommand command,
        IReadOnlyList<Guid> full,
        CancellationToken token
    ) =>
        db.Database.ExecuteSqlAsync(
            $"""
            UPDATE reward_enemy_settlement SET full_inventory_hero_ids={full.ToArray()}
            WHERE run_id={command.RunId} AND enemy_id={command.EnemyId}
            """,
            token
        );

    public static async Task<GrantEnemyLootResult> ReplayAsync(
        RewardDbContext db,
        GrantEnemyLootCommand command,
        CancellationToken token
    )
    {
        var receipt = await db
            .Database.SqlQuery<Receipt>(
                $"""
                SELECT combat_id AS "Combat",loot_table_id AS "Table",enemy_type AS "EnemyType",
                       recipients AS "Recipients",full_inventory_hero_ids AS "Full"
                FROM reward_enemy_settlement WHERE run_id={command.RunId} AND enemy_id={command.EnemyId}
                """
            )
            .SingleOrDefaultAsync(token);
        var roster = Recipients(command);
        if (
            receipt != null
            && (
                receipt.EnemyType != command.EnemyType.ToCode()
                || receipt.Table != command.LootTableId
                || !roster.SequenceEqual(receipt.Recipients)
                || (
                    command.CombatId.HasValue
                    && receipt.Combat.HasValue
                    && command.CombatId != receipt.Combat
                )
            )
        )
            throw Conflict(command);

        var grants = await Grants(db, command)
            .Include(r => r.Items)
            .OrderBy(r => r.HeroId)
            .ToListAsync(token);
        var original = command with { CombatId = receipt?.Combat };
        if (grants.Any(r => r.RewardKey != original.RewardKey(r.HeroId)))
            throw Conflict(command);
        var owners = grants
            .Select(r => $"{r.HeroId:D}:{r.RecipientPlayerId:D}")
            .Order(StringComparer.Ordinal);
        // A full solo bag is the only settled draw without a persisted reward.
        if (
            !(grants.Count == 0 && roster.Length == 1 && receipt?.Full.Length == 1)
            && !roster.SequenceEqual(owners)
        )
            throw Conflict(command);
        return new GrantEnemyLootResult(
            command.EnemyId,
            grants.Select(r => GrantedHeroLoot.FromReward(r, alreadyGranted: true)).ToArray(),
            receipt?.Full ?? []
        );
    }

    private static RewardConflictException Conflict(GrantEnemyLootCommand command) =>
        new(command.EnemyId.ToString(), "has already been settled with a different context");
}
