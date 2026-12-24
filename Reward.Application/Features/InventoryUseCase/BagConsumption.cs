using Reward.Application.Features.InventoryUseCase.CaptureCombatInventorySnapshot;
using Reward.Application.Messaging;
using Reward.Domain.Entities;
using Reward.Domain.Enums;
using Reward.Domain.Exceptions;
using Reward.Domain.Repositories;

namespace Reward.Application.Features.InventoryUseCase;

/// <summary>Actual bag delta returned by the command, distinct from the combat copy.</summary>
public sealed record BagDebit(
    Guid ItemId,
    Guid ItemInstanceId,
    int RemainingQuantity,
    IReadOnlyList<ConsumableEffectView> Effects,
    DateTimeOffset AppliedAt
);

/// <summary>
/// What it means to use a consumable of the bag, whether Combat or Dungeon asks for it. The
/// caller holds the lock of the inventory and has already ruled out a replay.
/// </summary>
internal static class BagConsumption
{
    public static ItemInstance GetConsumable(Inventory inventory, Guid? itemInstanceId)
    {
        ItemInstance itemInstance = inventory.ItemInstances.SingleOrDefault(instance =>
            instance.Id == itemInstanceId
        ) ?? throw new KeyNotFoundException($"Item instance '{itemInstanceId}' was not found.");

        ItemCategory category = itemInstance.Item.Category.Label.ToItemCategory();
        if (!category.IsConsumable())
        {
            throw new ItemNotConsumableException("Only consumables can be consumed.");
        }

        if (itemInstance.Status == ItemInstanceStatus.Reserved)
        {
            throw new ItemUnavailableException("A reserved consumable cannot be consumed.");
        }

        if (itemInstance.Quantity <= 0)
        {
            throw new ItemNotConsumableException("A consumable must have a positive quantity.");
        }

        return itemInstance;
    }

    /// <returns>
    /// The quantity left in the bag; the instance is removed at zero, except an empty flask, which
    /// stays until the next dungeon entry refills it.
    /// </returns>
    public static int TakeUnit(
        IInventoryRepository repository,
        Guid heroId,
        ItemInstance itemInstance,
        string idempotencyKey,
        DateTimeOffset now
    )
    {
        int remainingQuantity = itemInstance.Quantity - 1;
        if (remainingQuantity == 0 && !Flasks.IsFlask(itemInstance.ItemId))
        {
            repository.RemoveItemInstance(itemInstance);
        }
        else
        {
            itemInstance.Quantity = remainingQuantity;
            itemInstance.UpdatedAt = now;
        }

        // Committed with the consumption record of the caller (transactional outbox): a replay
        // never comes here, so the use is published exactly once.
        repository.AddOutboxMessage(
            InventoryOutboxMessages.CreateItemConsumed(
                heroId,
                itemInstance,
                idempotencyKey,
                remainingQuantity,
                now
            )
        );
        return remainingQuantity;
    }
}
