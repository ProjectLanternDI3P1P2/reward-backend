using MediatR;
using Microsoft.EntityFrameworkCore;
using Reward.Application.Features.RewardUseCase.GrantEnemyLoot;
using Reward.Application.Features.RewardUseCase.RecordCombatXp;
using Reward.Domain.Services;
using Reward.Infrastructure.Persistence;

namespace Reward.Infrastructure.Evidence;

/// <summary>Runs under the existing combat decision transaction and its per-combat lock.</summary>
internal sealed class CombatLootSettlement(
    RewardDbContext db,
    IRequestHandler<GrantEnemyLootCommand, GrantEnemyLootResult> grant,
    InventoryJournal journal,
    IClock clock
) : ICombatLootSettlement
{
    public async Task GrantAsync(
        IReadOnlyList<GrantEnemyLootCommand> enemies,
        CancellationToken token
    )
    {
        if (db.Database.CurrentTransaction == null)
            throw new InvalidOperationException("Combat loot requires the decision transaction.");
        // D04 can overtake D01 in the broker. Create only empty bags, never a flask refill.
        foreach (var actor in enemies[0].Participants.OrderBy(p => p.HeroId))
            await InventoryBoundary.EnsureBagAsync(db, actor.HeroId, clock.UtcNow, token);

        foreach (var enemy in enemies.OrderBy(e => e.EnemyId))
        {
            // Element identifiers can repeat on another run using the same seed. A second
            // combat against an already settled element cannot reroll a full-bag outcome.
            int inserted = await db.Database.ExecuteSqlAsync(
                $"""
                INSERT INTO reward_enemy_settlement(run_id,enemy_id,combat_id,loot_table_id)
                VALUES ({enemy.RunId},{enemy.EnemyId},{enemy.CombatId},{enemy.LootTableId})
                ON CONFLICT (run_id,enemy_id) DO NOTHING
                """,
                token
            );
            if (inserted == 0)
                continue;
            var result = await grant.Handle(enemy, token);
            await journal.AfterAsync(enemy, result, token);
            // Flush each enemy so the next draw observes the updated stacks. A failure
            // before the final XP decision still rolls back all draws and all R02 rows.
            await db.SaveChangesAsync(token);
            var full = result.FullInventoryHeroIds.ToArray();
            await db.Database.ExecuteSqlAsync(
                $"""
                UPDATE reward_enemy_settlement SET full_inventory_hero_ids={full}
                WHERE run_id={enemy.RunId} AND enemy_id={enemy.EnemyId}
                """,
                token
            );
        }
    }
}
