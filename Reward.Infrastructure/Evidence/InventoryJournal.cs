using Microsoft.EntityFrameworkCore;
using Reward.Application.Authorization;
using Reward.Application.Features.ChestUseCase.ClaimChestContents;
using Reward.Application.Features.InventoryUseCase.ConsumeCombatConsumable;
using Reward.Application.Features.InventoryUseCase.ConsumeConsumable;
using Reward.Application.Features.InventoryUseCase.EquipItem;
using Reward.Application.Features.InventoryUseCase.RefillRunFlasks;
using Reward.Application.Features.InventoryUseCase.UnequipItem;
using Reward.Application.Features.RewardUseCase.AwardUniqueGroupReward;
using Reward.Application.Features.RewardUseCase.GenerateChestLoot;
using Reward.Application.Features.RewardUseCase.GrantEnemyLoot;
using Reward.Application.Features.RewardUseCase.GrantReward;
using Reward.Domain.Entities;
using Reward.Domain.Enums;
using Reward.Domain.Services;
using Reward.Infrastructure.Persistence;
using RewardEntity = Reward.Domain.Entities.Reward;

namespace Reward.Infrastructure.Evidence;

/// <summary>Translates only changes staged in this command's transaction, never HTTP attempts.</summary>
public sealed class InventoryJournal(
    RewardDbContext db,
    IClock clock,
    HeroAccessContext? access = null
)
{
    public async Task<object?> BeforeAsync(object command, CancellationToken token)
    {
        if (InventoryDebit.From(command) is { } debit)
            return await debit.ReplayAsync(db, token);
        if (
            command is GrantEnemyLootCommand { Outcome: CombatOutcome.Won } enemy
            && RewardEligibilityPolicy.GetEligibleParticipants(enemy.Participants).Count > 0
            && !await EnemySettlement.TryReserveAsync(db, enemy, token)
        )
            return await EnemySettlement.ReplayAsync(db, enemy, token);
        if (command is RefillRunFlasksCommand { PlayerId: not null } refill)
        {
            // The bag remembers only the latest run. A delayed retry of an older run must not refill it.
            await db.Database.ExecuteSqlAsync(
                $"SELECT pg_advisory_xact_lock(hashtextextended({refill.HeroId.ToString()},7313))",
                token
            );
            var stream = new InventoryStream(db, refill.RunId, refill.HeroId);
            if (
                await stream.CountAsync("R15", token) > 0
                || !await InventoryBoundary.AcceptsAsync(db, refill.HeroId, refill.RunId, token)
            )
                return false;
        }
        return null;
    }

    public async Task<T> AfterAsync<T>(object command, T response, CancellationToken token)
    {
        if (InventoryDebit.From(command) is { } debit)
            return (T)await debit.RecordAsync(db, response!, token);
        if (
            command is GrantEnemyLootCommand enemy
            && response is GrantEnemyLootResult { FullInventoryHeroIds.Count: > 0 } result
        )
            await EnemySettlement.RecordFullBagsAsync(
                db,
                enemy,
                result.FullInventoryHeroIds,
                token
            );
        var now = clock.UtcNow;
        switch (command)
        {
            case RefillRunFlasksCommand { PlayerId: not null } refill when response is true:
                await RefillAsync(refill, now, token);
                break;
            case EquipItemCommand equip:
                await GearAsync(equip.HeroId, equip.ItemInstanceId, "equipped", now, token);
                break;
            case UnequipItemCommand unequip:
                await GearAsync(unequip.HeroId, unequip.ItemInstanceId, "unequipped", now, token);
                break;
            case ConsumeCombatConsumableCommand combat
                when response is ConsumeCombatConsumableResult { AlreadyConsumed: false }:
                await InvalidateAsync(combat.HeroId, combat.RunId, now, token);
                break;
            case ConsumeConsumableCommand use
                when response is ConsumeConsumableResult { AlreadyConsumed: false }:
                if (await InventoryBoundary.ActiveRunAsync(db, use.HeroId, token) is { } run)
                    await InvalidateAsync(use.HeroId, run, now, token);
                break;
            case GenerateChestLootCommand
            {
                OpenerHeroId: { } hero,
                OpenerPlayerId: { } player
            } generate
                when response is GenerateChestLootResult generated
                    && generated.OpenerHeroId == hero:
                var generation = db.ChestLootGenerations.Local.Single(x =>
                    x.RewardId == generated.RewardId
                );
                if (
                    generated.AlreadyGenerated
                    && !db.Entry(generation).Property(x => x.OpenerHeroId).IsModified
                )
                    break;
                var stream = new InventoryStream(db, generate.DungeonRunId, hero);
                await stream.LockAsync(player, token);
                await stream.AppendAsync(
                    "R03",
                    new
                    {
                        generation.ChestId,
                        generation.RewardId,
                        GenerationId = generation.Id,
                        generation.CommandId,
                        generation.LootTableId,
                        generation.Floor,
                    },
                    generation.CreatedAt,
                    token
                );
                break;
            case ClaimChestContentsCommand claim
                when response is ClaimChestContentsResult { AlreadyEmpty: false } claimed:
                await ClaimAsync(claim, claimed, token);
                break;
            case GrantEnemyLootCommand or GrantRewardCommand or AwardUniqueGroupRewardCommand:
                await GrantsAsync((command as GrantEnemyLootCommand)?.CombatId, token);
                break;
        }
        return response;
    }

    private async Task InvalidateAsync(
        Guid hero,
        Guid run,
        DateTimeOffset at,
        CancellationToken token
    )
    {
        // A legacy debit lacks its caller's use_id. Never turn it into a certified zero.
        var stream = new InventoryStream(db, run, hero);
        await stream.LockAsync(null, token);
        await stream.MarkIncompleteAsync(token);
        await stream.RefreshClosureAsync(at, token);
    }

    private async Task RefillAsync(
        RefillRunFlasksCommand refill,
        DateTimeOffset at,
        CancellationToken token
    )
    {
        var stream = new InventoryStream(db, refill.RunId, refill.HeroId);
        await stream.LockAsync(refill.PlayerId, token);
        var bag = db.Inventories.Local.Single(x => x.HeroId == refill.HeroId);
        var stacks = Flasks
            .ChargesFor(refill.ClassCode)
            .Keys.Select(itemId =>
            {
                var held = bag.ItemInstances.SingleOrDefault(x => x.ItemId == itemId);
                var before =
                    held == null || db.Entry(held).State == EntityState.Added
                        ? 0
                        : db.Entry(held).Property(x => x.Quantity).OriginalValue;
                return new
                {
                    ItemId = itemId,
                    Before = before,
                    After = held?.Quantity ?? 0,
                    Status = held == null ? "no_space" : "refilled",
                };
            })
            .ToArray();
        await stream.AppendAsync(
            "R15",
            new
            {
                RefillId = Guid.NewGuid(),
                AppliedAt = at,
                Stacks = stacks,
            },
            at,
            token
        );
        await stream.RefreshClosureAsync(at, token);
    }

    internal async Task SnapshotAsync(
        InventoryStream stream,
        Guid heroId,
        string? classCode,
        DateTimeOffset at,
        bool complete,
        CancellationToken token
    )
    {
        var equipped = await db
            .Equipment.AsNoTracking()
            .Where(e => e.HeroId == heroId)
            .Select(e => new
            {
                e.Slot.Name,
                e.ItemInstanceId,
                e.ItemInstance.ItemId,
                Category = e.ItemInstance.Item.Category.Label,
                Rarity = e.ItemInstance.Item.Rarity.Label,
            })
            .ToDictionaryAsync(e => e.Name, token);
        var slots = ItemCategoryEquipmentExtensions
            .AllSlotCodes.Select(code =>
            {
                var item = equipped.GetValueOrDefault(code);
                return new
                {
                    Slot = code.ToLowerInvariant(),
                    InstanceId = item?.ItemInstanceId,
                    DefinitionId = item?.ItemId,
                    IsWeapon = item?.Category.TryToItemCategory()?.IsWeapon(),
                    Rarity = item?.Rarity.ToLowerInvariant(),
                };
            })
            .ToArray();
        await stream.AppendAsync(
            "R08",
            new
            {
                SnapshotId = Guid.NewGuid(),
                Revision = 1,
                EffectiveAt = at,
                ClassCode = classCode?.ToLowerInvariant(),
                AllowedSlots = slots.Select(x => x.Slot),
                Slots = slots,
                Complete = complete
                    && slots.Count(x => x.InstanceId.HasValue) == equipped.Count
                    && slots.All(x => !x.InstanceId.HasValue || x.IsWeapon.HasValue),
            },
            at,
            token
        );
    }

    private async Task GearAsync(
        Guid hero,
        Guid instance,
        string change,
        DateTimeOffset at,
        CancellationToken token
    )
    {
        var run = await InventoryBoundary.ActiveRunAsync(db, hero, token);
        var stream = new InventoryStream(db, run, hero);
        await stream.LockAsync(access?.VerifiedHero?.PlayerId, token);
        if (!stream.HasOwner || stream.Closed)
            return;
        var pending = db
            .ChangeTracker.Entries<Equipment>()
            .Where(e => e.Entity.HeroId == hero)
            .ToList();
        var removed = pending
            .Where(x => x.State == EntityState.Deleted)
            .ToDictionary(x => x.Entity.SlotId, x => x.Entity.ItemInstanceId);
        var added = pending
            .Where(x => x.State == EntityState.Added)
            .ToDictionary(x => x.Entity.SlotId, x => x.Entity.ItemInstanceId);
        var names = await db
            .EquipmentSlots.AsNoTracking()
            .ToDictionaryAsync(x => x.Id, x => x.Name.ToLowerInvariant(), token);
        var slots = removed
            .Keys.Union(added.Keys)
            .Order()
            .Select(id => new
            {
                Code = names[id],
                BeforeId = removed.TryGetValue(id, out var before) ? (Guid?)before : null,
                AfterId = added.TryGetValue(id, out var after) ? (Guid?)after : null,
            })
            .Where(x => x.BeforeId != x.AfterId)
            .ToArray();
        if (slots.Length == 0)
            return;
        var item = db.ItemInstances.Local.Single(x => x.Id == instance);
        var rarity = await db
            .Rarities.Where(x => x.Id == item.Item.RarityId)
            .Select(x => x.Label)
            .SingleAsync(token);
        await stream.AppendAsync(
            "R06",
            new
            {
                ChangeId = Guid.NewGuid(),
                EquipmentSeq = 1 + await stream.CountAsync("R06", token),
                Change = change,
                item.ItemId,
                ItemInstanceId = instance,
                Slots = slots,
                IsWeapon = item.Item.Category.Label.TryToItemCategory()?.IsWeapon(),
                Rarity = rarity.ToLowerInvariant(),
            },
            at,
            token
        );
    }

    public async Task ClaimAsync(
        ClaimChestContentsCommand request,
        ClaimChestContentsResult? result,
        CancellationToken token
    )
    {
        var stream = new InventoryStream(db, request.DungeonRunId, request.HeroId);
        await stream.LockAsync(access?.VerifiedHero?.PlayerId, token);
        if (!stream.HasOwner)
            return;
        var generation = await db
            .ChestLootGenerations.AsNoTracking()
            .SingleAsync(
                x =>
                    x.DungeonRunId == request.DungeonRunId
                    && x.ChestId == request.ChestId
                    && x.OpenerHeroId == request.HeroId,
                token
            );
        var at = clock.UtcNow;
        var ids = new List<Guid>();
        var seq = await stream.CountAsync("R02", token);
        foreach (var line in result?.Items ?? [])
        {
            var id = Guid.NewGuid();
            ids.Add(id);
            var attribution = new Attribution(
                generation.RewardId,
                RewardSourceType.Chest,
                generation.ChestId,
                RewardDistribution.Individual,
                at
            );
            var grant = new Grant(id, line.ItemId, line.ItemInstanceId, line.Quantity);
            await GrantAsync(stream, attribution, grant, ++seq, token);
        }
        int revision = await db
            .Database.SqlQuery<int>(
                $"""
                SELECT 1+count(*)::int AS "Value" FROM inventory_evidence
                WHERE kind='R04' AND run_id={request.DungeonRunId} AND hero_id={request.HeroId}
                    AND body->>'chest_id'={request.ChestId.ToString()}
                """
            )
            .SingleAsync(token);
        await stream.AppendAsync(
            "R04",
            new
            {
                ClaimId = Guid.NewGuid(),
                generation.RewardId,
                request.ChestId,
                Revision = revision,
                Status = result == null ? "refused" : "claimed",
                Reason = result == null ? "no_space" : "transferred",
                TransferredLineIds = ids,
            },
            at,
            token
        );
        if (ids.Count > 0)
            await stream.RefreshClosureAsync(at, token);
    }

    private async Task GrantsAsync(Guid? combatId, CancellationToken token)
    {
        var rewards = db
            .ChangeTracker.Entries<RewardEntity>()
            .Where(e => e.State == EntityState.Added && e.Entity.Status == RewardStatus.Applied)
            .Select(e => e.Entity)
            .OrderBy(r => r.HeroId)
            .ToList();
        foreach (var reward in rewards)
        {
            if (reward.Items.Count == 0)
                continue;
            var stream = new InventoryStream(db, reward.RunId, reward.HeroId);
            await stream.LockAsync(reward.RecipientPlayerId, token);
            var source = Enum.GetValues<RewardSourceType>()
                .Single(s => s.ToCode() == reward.RewardSource.Name);
            int seq = await stream.CountAsync("R02", token);
            var attribution = new Attribution(
                reward.Id,
                source,
                reward.CauseId,
                reward.Distribution,
                reward.CreatedAt,
                combatId
            );
            foreach (var line in reward.Items)
            {
                var grant = new Grant(line.Id, line.ItemId, line.ItemInstanceId, line.Quantity);
                await GrantAsync(stream, attribution, grant, ++seq, token);
            }
            await stream.RefreshClosureAsync(reward.CreatedAt, token);
        }
    }

    private sealed record Attribution(
        Guid RewardId,
        RewardSourceType Source,
        Guid? Cause,
        RewardDistribution Distribution,
        DateTimeOffset At,
        Guid? CombatId = null
    );

    private sealed record Grant(Guid GrantLineId, Guid ItemId, Guid? Instance, int Quantity);

    private async Task GrantAsync(
        InventoryStream stream,
        Attribution origin,
        Grant line,
        int seq,
        CancellationToken token
    )
    {
        var item = db.Items.Local.Single(i => i.Id == line.ItemId);
        await stream.AppendAsync(
            "R02",
            new
            {
                line.GrantLineId,
                origin.RewardId,
                origin.CombatId,
                ChestId = origin.Source == RewardSourceType.Chest ? origin.Cause : null,
                EnemyId = origin.Source == RewardSourceType.Chest ? null : origin.Cause,
                line.ItemId,
                ItemInstanceId = item.Stackable ? null : line.Instance,
                line.Quantity,
                SourceDetail = origin.Source switch
                {
                    RewardSourceType.Chest => "chest",
                    RewardSourceType.Boss => "boss",
                    _ => "enemy",
                },
                origin.Distribution,
                Rarity = item.Rarity.Label.ToLowerInvariant(),
                Category = item.Category.Label.ToLowerInvariant(),
                AcquisitionKind = "loot",
                GrantSeq = seq,
            },
            origin.At,
            token
        );
    }
}
