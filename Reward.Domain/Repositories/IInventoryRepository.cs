using Reward.Domain.Entities;

namespace Reward.Domain.Repositories;

public interface IInventoryRepository
{
    Task<Inventory?> GetByHeroIdAsync(Guid heroId, CancellationToken cancellationToken);

    Task<Inventory?> GetByHeroIdForUpdateAsync(Guid heroId, CancellationToken cancellationToken);

    Task<Item?> GetItemByIdAsync(Guid itemId, CancellationToken cancellationToken);

    Task<IReadOnlyList<EquipmentSlot>> GetEquipmentSlotsByNamesAsync(
        IReadOnlyCollection<string> names,
        CancellationToken cancellationToken
    );

    Task<bool> HasActiveMarketplaceListingAsync(
        Guid itemInstanceId,
        CancellationToken cancellationToken
    );

    Task<ItemInstance?> GetItemInstanceByIdempotencyKeyAsync(
        string idempotencyKey,
        CancellationToken cancellationToken
    );

    Task<ConsumableUse?> GetConsumableUseByIdempotencyKeyAsync(
        string idempotencyKey,
        CancellationToken cancellationToken
    );

    /// <summary>Tracks a hero's new, empty bag (its first chest creates it).</summary>
    void AddInventory(Inventory inventory);

    /// <summary>Tracks a new stack; does nothing for a stack already in the bag.</summary>
    void AddItemInstance(ItemInstance itemInstance);

    void AddConsumableUse(ConsumableUse consumableUse);

    void AddEquipment(Equipment equipment);

    void RemoveEquipment(Equipment equipment);

    void RemoveItemInstance(ItemInstance itemInstance);

    /// <summary>
    /// Enqueues an integration event in the current unit of work (transactional outbox):
    /// it is committed or rolled back together with the inventory change.
    /// </summary>
    void AddOutboxMessage(OutboxMessage message);

    Task<ActiveEquipmentSnapshot?> GetActiveEquipmentByHeroIdAsync(
        Guid heroId,
        CancellationToken cancellationToken
    );
}
