using Microsoft.EntityFrameworkCore;
using Reward.Domain.Entities;
using Reward.Domain.Repositories;

namespace Reward.Infrastructure.Persistence.Repositories;

public sealed class CombatInventoryRepository(RewardDbContext dbContext)
    : ICombatInventoryRepository
{
    public async Task<Guid?> LockInventoryAsync(Guid heroId, CancellationToken cancellationToken)
    {
        // Use the same lock as permanent inventory writes. Under READ COMMITTED, a request
        // waiting here sees the previous transaction's committed session in the next statement.
        List<Inventory> inventories = await dbContext
            .Inventories.FromSqlInterpolated(
                $"SELECT * FROM inventory WHERE hero_id = {heroId} FOR UPDATE"
            )
            .AsNoTracking()
            .ToListAsync(cancellationToken);
        return inventories.SingleOrDefault()?.Id;
    }

    public async Task<Guid> CreateInventoryAsync(
        Inventory inventory,
        CancellationToken cancellationToken
    )
    {
        // There is no row to lock yet: serialize the first creation on the hero instead.
        string lockKey = $"inventory:{inventory.HeroId}";
        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended({lockKey}, 0))",
            cancellationToken
        );
        if (await LockInventoryAsync(inventory.HeroId, cancellationToken) is { } existingId)
        {
            return existingId;
        }

        dbContext.Inventories.Add(inventory);
        await dbContext.SaveChangesAsync(cancellationToken);
        return inventory.Id;
    }

    public Task<Inventory> LoadInventoryAsync(
        Guid inventoryId,
        CancellationToken cancellationToken
    ) =>
        dbContext
            .Inventories.Include(x => x.ItemInstances)
                .ThenInclude(x => x.Item)
                    .ThenInclude(x => x.Category)
            .Include(x => x.ItemInstances)
                .ThenInclude(x => x.Item)
                    .ThenInclude(x => x.Modifiers)
                        .ThenInclude(x => x.Modifier)
            .Include(x => x.ItemInstances)
                .ThenInclude(x => x.Item)
                    .ThenInclude(x => x.Effects)
            .Include(x => x.ItemInstances)
                .ThenInclude(x => x.Equipment)
                    .ThenInclude(x => x.Slot)
            .AsSingleQuery()
            .SingleAsync(x => x.Id == inventoryId, cancellationToken);

    public Task<RunInventorySession?> GetSessionAsync(
        Guid inventoryId,
        Guid runId,
        CancellationToken cancellationToken
    ) =>
        dbContext
            .RunInventorySessions.Include(x => x.ItemStates)
                .ThenInclude(x => x.Item)
                    .ThenInclude(x => x.Category)
            .Include(x => x.ItemStates)
                .ThenInclude(x => x.Item)
                    .ThenInclude(x => x.Modifiers)
                        .ThenInclude(x => x.Modifier)
            .Include(x => x.ItemStates)
                .ThenInclude(x => x.Item)
                    .ThenInclude(x => x.Effects)
            .Include(x => x.EquipmentStates)
                .ThenInclude(x => x.Slot)
            .AsSingleQuery()
            .SingleOrDefaultAsync(
                x =>
                    x.InventorySnapshot.InventoryId == inventoryId
                    && x.InventorySnapshot.RunId == runId,
                cancellationToken
            );

    public Task<bool> SnapshotExistsAsync(
        Guid inventoryId,
        Guid runId,
        CancellationToken cancellationToken
    ) =>
        dbContext.InventorySnapshots.AnyAsync(
            x => x.InventoryId == inventoryId && x.RunId == runId,
            cancellationToken
        );

    public void AddSession(RunInventorySession session) =>
        dbContext.RunInventorySessions.Add(session);

    public async Task<RunConsumableUse?> LockAndGetUseAsync(
        string key,
        CancellationToken cancellationToken
    )
    {
        // Always lock the hero inventory first, then the global consumption key.
        // Keep this advisory namespace separate from other Rewards operations.
        string lockKey = $"run-consumable:{key}";
        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended({lockKey}, 0))",
            cancellationToken
        );
        return await dbContext.RunConsumableUses.FindAsync([key], cancellationToken);
    }

    public void AddUse(RunConsumableUse use) => dbContext.RunConsumableUses.Add(use);
}
