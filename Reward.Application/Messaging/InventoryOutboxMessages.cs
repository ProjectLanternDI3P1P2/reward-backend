using Google.Protobuf;
using Reward.Contracts.Events.V1;
using Reward.Domain.Entities;

namespace Reward.Application.Messaging;

/// <summary>
/// Builds the integration events of inventory changes. They are stored in the outbox
/// inside the command transaction (transactional outbox): the inventory change and the
/// event commit or roll back together, and the outbox worker publishes them afterwards.
/// </summary>
public static class InventoryOutboxMessages
{
    public const string EquipmentChangedEventType = "rewards.equipment-changed";
    public const string ItemConsumedEventType = "rewards.inventory-item-consumed";

    public const string Equipped = "EQUIPPED";
    public const string Unequipped = "UNEQUIPPED";

    public static OutboxMessage CreateEquipmentChanged(
        Guid heroId,
        ItemInstance itemInstance,
        string change,
        IEnumerable<string> slotCodes,
        IEnumerable<Guid> displacedItemInstanceIds,
        DateTimeOffset occurredAt
    )
    {
        var payload = new EquipmentChanged
        {
            HeroId = heroId.ToString(),
            ItemInstanceId = itemInstance.Id.ToString(),
            ItemId = itemInstance.ItemId.ToString(),
            Change = change,
        };
        payload.SlotCodes.AddRange(slotCodes);
        payload.DisplacedItemInstanceIds.AddRange(
            displacedItemInstanceIds.Select(id => id.ToString())
        );

        // Correlate every equipment event of a hero so consumers can order them per hero.
        return Create(
            heroId.ToString(),
            EquipmentChangedEventType,
            occurredAt,
            payload.ToByteArray()
        );
    }

    public static OutboxMessage CreateItemConsumed(
        Guid heroId,
        ItemInstance itemInstance,
        string idempotencyKey,
        int remainingQuantity,
        DateTimeOffset occurredAt
    )
    {
        var payload = new InventoryItemConsumed
        {
            HeroId = heroId.ToString(),
            ItemInstanceId = itemInstance.Id.ToString(),
            ItemId = itemInstance.ItemId.ToString(),
            IdempotencyKey = idempotencyKey,
            RemainingQuantity = remainingQuantity,
        };

        // The client idempotency key is the causation: it ties the event to the request.
        return Create(
            heroId.ToString(),
            ItemConsumedEventType,
            occurredAt,
            payload.ToByteArray(),
            causationId: idempotencyKey
        );
    }

    private static OutboxMessage Create(
        string correlationId,
        string type,
        DateTimeOffset occurredAt,
        byte[] payload,
        string? causationId = null
    ) =>
        new()
        {
            Id = Guid.NewGuid(),
            CorrelationId = correlationId,
            CausationId = causationId ?? correlationId,
            Type = type,
            Version = 1,
            OccurredAtUtc = occurredAt,
            Producer = "reward",
            Payload = payload,
        };
}
