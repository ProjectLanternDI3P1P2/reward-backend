using MediatR;
using Reward.Application.Messaging;
using Reward.Domain.Entities;
using Reward.Domain.Enums;
using Reward.Domain.Repositories;
using Reward.Domain.Services;

namespace Reward.Application.Features.InventoryUseCase.UnequipItem;

public sealed class UnequipItemCommandHandler(IInventoryRepository repository, IClock clock)
    : IRequestHandler<UnequipItemCommand>
{
    public async Task Handle(UnequipItemCommand request, CancellationToken cancellationToken)
    {
        Inventory inventory =
            await repository.GetByHeroIdForUpdateAsync(request.HeroId, cancellationToken)
            ?? throw new KeyNotFoundException(
                $"Inventory for hero '{request.HeroId}' was not found."
            );

        ItemInstance itemInstance =
            inventory.ItemInstances.SingleOrDefault(instance =>
                instance.Id == request.ItemInstanceId
            )
            ?? throw new KeyNotFoundException(
                $"Item instance '{request.ItemInstanceId}' was not found."
            );

        if (itemInstance.Status != ItemInstanceStatus.Equipped)
        {
            return;
        }

        List<Equipment> freedEquipment = itemInstance.Equipment.ToList();
        foreach (Equipment equipment in freedEquipment)
        {
            repository.RemoveEquipment(equipment);
        }

        DateTimeOffset now = clock.UtcNow;
        itemInstance.Status = ItemInstanceStatus.Available;
        itemInstance.UpdatedAt = now;

        // Slot ids are resolved to their stable codes for the public event.
        HashSet<Guid> freedSlotIds = freedEquipment
            .Select(equipment => equipment.SlotId)
            .ToHashSet();
        IReadOnlyList<EquipmentSlot> slots =
            await repository.GetEquipmentSlotsByNamesAsync(
                ItemCategoryEquipmentExtensions.AllSlotCodes,
                cancellationToken
            ) ?? [];

        // Committed with the unequip itself (transactional outbox). A no-op unequip
        // returned earlier and publishes nothing.
        repository.AddOutboxMessage(
            InventoryOutboxMessages.CreateEquipmentChanged(
                request.HeroId,
                itemInstance,
                InventoryOutboxMessages.Unequipped,
                slots.Where(slot => freedSlotIds.Contains(slot.Id)).Select(slot => slot.Name),
                [],
                now
            )
        );
    }
}
