using MediatR;
using Reward.Application.Authorization;
using Reward.Application.Messaging;
using Reward.Application.Ports;
using Reward.Domain.Entities;
using Reward.Domain.Enums;
using Reward.Domain.Exceptions;
using Reward.Domain.Repositories;
using Reward.Domain.Services;

namespace Reward.Application.Features.InventoryUseCase.EquipItem;

public sealed class EquipItemCommandHandler(
    IInventoryRepository repository,
    HeroAccessContext heroAccess,
    IClock clock
) : IRequestHandler<EquipItemCommand>
{
    public async Task Handle(EquipItemCommand request, CancellationToken cancellationToken)
    {
        Inventory inventory = await repository.GetByHeroIdForUpdateAsync(
            request.HeroId,
            cancellationToken
        )
            ?? throw new KeyNotFoundException(
                $"Inventory for hero '{request.HeroId}' was not found."
            );

        ItemInstance itemInstance = inventory.ItemInstances.SingleOrDefault(instance =>
            instance.Id == request.ItemInstanceId
        )
            ?? throw new KeyNotFoundException(
                $"Item instance '{request.ItemInstanceId}' was not found."
            );

        if (itemInstance.Status == ItemInstanceStatus.Reserved)
        {
            throw new ItemUnavailableException("A reserved item cannot be equipped.");
        }

        if (await repository.HasActiveMarketplaceListingAsync(itemInstance.Id, cancellationToken))
        {
            throw new ItemUnavailableException("A listed item cannot be equipped.");
        }

        // Equipping is a player action: the hero was verified as owned by the caller, with its
        // level and classes, by HeroOwnershipBehavior. Without that verification, refuse.
        HeroProfile hero =
            heroAccess.VerifiedHero is { } verified && verified.HeroId == request.HeroId
                ? verified
                : throw new UnauthorizedException(
                    "Equipping requires a player identity verified for this hero."
                );
        if (itemInstance.Item.GetEquipBlockReason(hero.Level, hero.ClassTags) is { } reason)
        {
            throw new ItemNotEquippableException(reason);
        }

        ItemCategory category = itemInstance.Item.Category.Label.ToItemCategory();
        IReadOnlyList<EquipmentSlotName> compatibleSlotNames = category.GetCompatibleSlotNames(
            itemInstance.Item.CatalogueCode
        );
        if (compatibleSlotNames.Count == 0)
        {
            throw new ItemNotEquippableException("This item category cannot be equipped.");
        }

        IReadOnlyList<EquipmentSlot> compatibleSlots =
            await repository.GetEquipmentSlotsByNamesAsync(
                compatibleSlotNames.Select(slot => slot.ToCode()).ToList(),
                cancellationToken
            );
        if (compatibleSlots.Count != compatibleSlotNames.Count)
        {
            throw new InvalidOperationException("The required equipment slots are not configured.");
        }

        EquipmentSlot requestedSlot = compatibleSlots.SingleOrDefault(slot =>
            slot.Id == request.SlotId
        )
            ?? throw new ItemNotEquippableException(
                "The selected slot is not compatible with this item."
            );
        IReadOnlyList<EquipmentSlot> targetSlots = category.IsTwoHanded(
            itemInstance.Item.CatalogueCode
        )
            ? compatibleSlots
            : [requestedSlot];

        DateTimeOffset now = clock.UtcNow;
        HashSet<Guid> requiredSlotIds = targetSlots.Select(slot => slot.Id).ToHashSet();
        List<ItemInstance> displacedItems = inventory
            .ItemInstances.Where(instance =>
                instance.Id != itemInstance.Id
                && instance.Equipment.Any(equipment => requiredSlotIds.Contains(equipment.SlotId))
            )
            .ToList();

        foreach (ItemInstance displacedItem in displacedItems)
        {
            foreach (Equipment equipment in displacedItem.Equipment.ToList())
            {
                repository.RemoveEquipment(equipment);
            }

            displacedItem.Status = ItemInstanceStatus.Available;
            displacedItem.UpdatedAt = now;
        }

        foreach (Equipment equipment in itemInstance.Equipment.ToList())
        {
            repository.RemoveEquipment(equipment);
        }

        foreach (EquipmentSlot slot in targetSlots)
        {
            repository.AddEquipment(
                new Equipment
                {
                    Id = Guid.NewGuid(),
                    HeroId = request.HeroId,
                    ItemInstanceId = itemInstance.Id,
                    SlotId = slot.Id,
                    Quantity = 1,
                    CreatedAt = now,
                    UpdatedAt = now,
                }
            );
        }

        itemInstance.Status = ItemInstanceStatus.Equipped;
        itemInstance.UpdatedAt = now;

        // Same transaction as the equipment rows: Combat and Leaderboard are told only
        // about a change that was actually committed.
        repository.AddOutboxMessage(
            InventoryOutboxMessages.CreateEquipmentChanged(
                request.HeroId,
                itemInstance,
                InventoryOutboxMessages.Equipped,
                targetSlots.Select(slot => slot.Name),
                displacedItems.Select(item => item.Id),
                now
            )
        );
    }
}
