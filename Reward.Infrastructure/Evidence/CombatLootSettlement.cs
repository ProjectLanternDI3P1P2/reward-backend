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
        // Both the RPC and the broker reserve the draw before locking any bags.
        var pending = new List<GrantEnemyLootCommand>();
        foreach (var enemy in enemies.OrderBy(e => e.EnemyId))
            if (await EnemySettlement.TryReserveAsync(db, enemy, token))
                pending.Add(enemy);
        if (pending.Count == 0)
            return;

        // D04 can overtake D01 in the broker. Create only empty bags, never a flask refill.
        foreach (var actor in enemies[0].Participants.OrderBy(p => p.HeroId))
            await InventoryBoundary.EnsureBagAsync(db, actor.HeroId, clock.UtcNow, token);

        foreach (var enemy in pending)
        {
            var result = await grant.Handle(enemy, token);
            await journal.AfterAsync(enemy, result, token);
            // Flush each enemy so the next draw observes the updated stacks. A failure
            // before the final XP decision still rolls back all draws and all R02 rows.
            await db.SaveChangesAsync(token);
        }
    }
}
