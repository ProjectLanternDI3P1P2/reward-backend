using System.Data;
using Microsoft.EntityFrameworkCore;
using Reward.Domain.Entities;
using Reward.Domain.Repositories;

namespace Reward.Infrastructure.Persistence.Repositories;

public sealed class InventoryRepository(RewardDbContext dbContext) : IInventoryRepository
{
    public Task<Inventory?> GetByHeroIdAsync(Guid heroId, CancellationToken cancellationToken) =>
        dbContext
            .Inventories.AsNoTracking()
            // One SQL query per collection instead of one joined result: with up to 60
            // stacks per hero and their equipment rows, a single JOIN repeats every inventory
            // and item column for each combination (cartesian explosion).
            .AsSplitQuery()
            .Include(inventory => inventory.ItemInstances)
                .ThenInclude(itemInstance => itemInstance.Item)
                    .ThenInclude(item => item.Category)
            .Include(inventory => inventory.ItemInstances)
                .ThenInclude(itemInstance => itemInstance.Item)
                    .ThenInclude(item => item.Rarity)
            .Include(inventory => inventory.ItemInstances)
                .ThenInclude(itemInstance => itemInstance.Item)
                    .ThenInclude(item => item.Modifiers)
                        .ThenInclude(itemModifier => itemModifier.Modifier)
            .Include(inventory => inventory.ItemInstances)
                .ThenInclude(itemInstance => itemInstance.Item)
                    .ThenInclude(item => item.ClassTags)
                        .ThenInclude(itemClassTag => itemClassTag.ClassTag)
            .Include(inventory => inventory.ItemInstances)
                .ThenInclude(itemInstance => itemInstance.Item)
                    .ThenInclude(item => item.Effects)
            .Include(inventory => inventory.ItemInstances)
                .ThenInclude(itemInstance => itemInstance.Equipment)
            .SingleOrDefaultAsync(inventory => inventory.HeroId == heroId, cancellationToken);

    public Task<Inventory?> GetByHeroIdForUpdateAsync(
        Guid heroId,
        CancellationToken cancellationToken
    ) =>
        dbContext
            .Inventories.FromSqlInterpolated(
                $"SELECT * FROM inventory WHERE hero_id = {heroId} FOR UPDATE"
            )
            .AsSplitQuery()
            .Include(inventory => inventory.ItemInstances)
                .ThenInclude(itemInstance => itemInstance.Item)
                    .ThenInclude(item => item.Category)
            .Include(inventory => inventory.ItemInstances)
                .ThenInclude(itemInstance => itemInstance.Item)
                    .ThenInclude(item => item.ClassTags)
                        .ThenInclude(itemClassTag => itemClassTag.ClassTag)
            .Include(inventory => inventory.ItemInstances)
                .ThenInclude(itemInstance => itemInstance.Item)
                    .ThenInclude(item => item.Effects)
            .Include(inventory => inventory.ItemInstances)
                .ThenInclude(itemInstance => itemInstance.Equipment)
            .SingleOrDefaultAsync(cancellationToken);

    public Task<Item?> GetItemByIdAsync(Guid itemId, CancellationToken cancellationToken) =>
        dbContext
            .Items.Include(item => item.Category)
            .Include(item => item.Rarity)
            .SingleOrDefaultAsync(item => item.Id == itemId, cancellationToken);

    public async Task<IReadOnlyList<EquipmentSlot>> GetEquipmentSlotsByNamesAsync(
        IReadOnlyCollection<string> names,
        CancellationToken cancellationToken
    ) =>
        await dbContext
            .EquipmentSlots.Where(slot => names.Contains(slot.Name))
            .ToListAsync(cancellationToken);

    public Task<bool> HasActiveMarketplaceListingAsync(
        Guid itemInstanceId,
        CancellationToken cancellationToken
    ) =>
        dbContext.MarketplaceListings.AnyAsync(
            listing =>
                listing.ItemInstanceId == itemInstanceId
                && (
                    listing.Status == MarketplaceListingStatus.Active
                    || listing.Status == MarketplaceListingStatus.Reserved
                ),
            cancellationToken
        );

    public Task<ItemInstance?> GetItemInstanceByIdempotencyKeyAsync(
        string idempotencyKey,
        CancellationToken cancellationToken
    ) =>
        dbContext.ItemInstances.SingleOrDefaultAsync(
            itemInstance => itemInstance.IdempotencyKey == idempotencyKey,
            cancellationToken
        );

    public Task<ConsumableUse?> GetConsumableUseByIdempotencyKeyAsync(
        string idempotencyKey,
        CancellationToken cancellationToken
    ) =>
        dbContext
            .ConsumableUses.Include(consumableUse => consumableUse.Item!.Effects)
            .SingleOrDefaultAsync(
                consumableUse => consumableUse.IdempotencyKey == idempotencyKey,
                cancellationToken
            );

    public void AddInventory(Inventory inventory) => dbContext.Inventories.Add(inventory);

    public void AddItemInstance(ItemInstance itemInstance)
    {
        // Adding a stack loaded with the bag would insert it a second time.
        if (dbContext.Entry(itemInstance).State == EntityState.Detached)
        {
            dbContext.ItemInstances.Add(itemInstance);
        }
    }

    public void AddConsumableUse(ConsumableUse consumableUse) =>
        dbContext.ConsumableUses.Add(consumableUse);

    public void AddEquipment(Equipment equipment) => dbContext.Equipment.Add(equipment);

    public void RemoveEquipment(Equipment equipment) => dbContext.Equipment.Remove(equipment);

    public void RemoveItemInstance(ItemInstance itemInstance)
    {
        dbContext.Equipment.RemoveRange(itemInstance.Equipment);
        dbContext.ItemInstances.Remove(itemInstance);
    }

    public void AddOutboxMessage(OutboxMessage message) => dbContext.OutboxMessages.Add(message);

    public async Task<ActiveEquipmentSnapshot?> GetActiveEquipmentByHeroIdAsync(
        Guid heroId,
        CancellationToken cancellationToken
    )
    {
        // Both reads share a repeatable-read snapshot so a concurrent equipment change
        // cannot produce slots and modifiers from different points in time.
        await using var transaction = await dbContext.Database.BeginTransactionAsync(
            IsolationLevel.RepeatableRead,
            cancellationToken
        );

        bool heroExists = await dbContext
            .Inventories.AsNoTracking()
            .AnyAsync(inventory => inventory.HeroId == heroId, cancellationToken);

        if (!heroExists)
        {
            return null;
        }

        List<EquipmentSlot> slots = await dbContext
            .EquipmentSlots.AsNoTracking()
            .ToListAsync(cancellationToken);

        List<Equipment> equippedItems = await dbContext
            .Equipment.AsNoTracking()
            .Where(equipment => equipment.HeroId == heroId)
            .Include(equipment => equipment.ItemInstance)
                .ThenInclude(itemInstance => itemInstance.Item)
                    .ThenInclude(item => item.Category)
            .Include(equipment => equipment.ItemInstance)
                .ThenInclude(itemInstance => itemInstance.Item)
                    .ThenInclude(item => item.Rarity)
            .Include(equipment => equipment.ItemInstance)
                .ThenInclude(itemInstance => itemInstance.Item)
                    .ThenInclude(item => item.Modifiers)
                        .ThenInclude(itemModifier => itemModifier.Modifier)
            .ToListAsync(cancellationToken);

        Dictionary<Guid, Equipment> equipmentBySlotId = equippedItems.ToDictionary(equipment =>
            equipment.SlotId
        );

        return new ActiveEquipmentSnapshot(
            heroId,
            slots
                .Select(slot => new ActiveEquipmentSlotSnapshot(
                    slot,
                    equipmentBySlotId.GetValueOrDefault(slot.Id)
                ))
                .ToList()
        );
    }
}
