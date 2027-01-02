using MediatR;
using Reward.Application.Authorization;
using Reward.Application.Ports;
using Reward.Domain.Entities;
using Reward.Domain.Enums;
using Reward.Domain.Repositories;

namespace Reward.Application.Features.InventoryUseCase.GetHeroInventory;

public sealed class GetHeroInventoryQueryHandler(
    IInventoryRepository repository,
    HeroAccessContext heroAccess
) : IRequestHandler<GetHeroInventoryQuery, HeroInventory?>
{
    public async Task<HeroInventory?> Handle(
        GetHeroInventoryQuery request,
        CancellationToken cancellationToken
    )
    {
        Inventory? inventory = await repository.GetByHeroIdAsync(request.HeroId, cancellationToken);
        if (inventory is null)
        {
            return null;
        }

        IReadOnlyList<EquipmentSlot> configuredSlots =
            await repository.GetEquipmentSlotsByNamesAsync(
                ItemCategoryEquipmentExtensions.AllSlotCodes,
                cancellationToken
            ) ?? [];
        Dictionary<Guid, EquipmentSlot> slotsById = configuredSlots.ToDictionary(slot => slot.Id);
        Dictionary<string, EquipmentSlot> slotsByName = configuredSlots.ToDictionary(
            slot => slot.Name,
            StringComparer.OrdinalIgnoreCase
        );

        // Set by HeroOwnershipBehavior on player requests only: internal callers get no reason.
        HeroProfile? hero =
            heroAccess.VerifiedHero?.HeroId == request.HeroId ? heroAccess.VerifiedHero : null;

        List<InventoryItem> items = [];
        List<InventoryItem> consumables = [];
        int activeWeaponBaseDamage = 0;

        foreach (
            ItemInstance itemInstance in inventory
                .ItemInstances.OrderBy(itemInstance => itemInstance.Item.Name)
                .ThenBy(itemInstance => itemInstance.Id)
        )
        {
            ItemCategory? category = TryParseCategory(itemInstance.Item.Category.Label);
            List<Equipment> heroEquipment = itemInstance
                .Equipment.Where(equipment => equipment.HeroId == request.HeroId)
                .ToList();
            IReadOnlyList<EquipmentSlotName> compatibleSlotNames = category?.GetCompatibleSlotNames(
                itemInstance.Item.CatalogueCode
            ) ?? [];

            InventoryItem item = new(
                itemInstance.Id,
                itemInstance.Item.Category.Label,
                itemInstance.Item.Name,
                itemInstance.Item.Rarity.Label,
                itemInstance.Status.ToCode(),
                itemInstance.Quantity,
                heroEquipment.Count > 0,
                itemInstance.Status == ItemInstanceStatus.Reserved
            )
            {
                EquippedSlots = heroEquipment
                    .Select(equipment =>
                        slotsById.TryGetValue(equipment.SlotId, out EquipmentSlot? slot)
                            ? ToSlot(slot)
                            : null
                    )
                    .OfType<InventorySlot>()
                    .ToList(),
                CompatibleSlots = compatibleSlotNames
                    .Select(name =>
                        slotsByName.TryGetValue(name.ToCode(), out EquipmentSlot? slot)
                            ? ToSlot(slot)
                            : null
                    )
                    .OfType<InventorySlot>()
                    .ToList(),
                Stats = (itemInstance.Item.Modifiers ?? [])
                    .Where(itemModifier => itemModifier.Modifier is not null)
                    .Select(itemModifier => new InventoryItemStat(
                        itemModifier.Modifier.Stat,
                        itemModifier.Modifier.Value,
                        itemModifier.Modifier.Type
                    ))
                    .OrderBy(stat => stat.Stat, StringComparer.Ordinal)
                    .ToList(),
                Power = Reward.Domain.Services.EquipmentPowers.For(itemInstance.Item.CatalogueCode),
                Scaling = Reward.Domain.Services.WeaponScaling.For(itemInstance.Item.CatalogueCode),
                TwoHanded = category?.IsTwoHanded(itemInstance.Item.CatalogueCode) == true,
                BaseDamage = itemInstance.Item.BaseDamage,
                VisualKey = itemInstance.Item.VisualKey,
                Description = itemInstance.Item.Description,
                LevelRequired = itemInstance.Item.LevelRequired,
                Effects = itemInstance
                    .Item.Effects.OrderBy(effect => effect.EffectCode)
                    .ThenBy(effect => effect.Id)
                    .Select(effect => new InventoryItemEffect(
                        effect.EffectCode.ToCode(),
                        effect.ValueType.ToCode(),
                        effect.Value,
                        effect.DurationTurns
                    ))
                    .ToList(),
                EquipBlockReason =
                    hero is not null && heroEquipment.Count == 0 && compatibleSlotNames.Count > 0
                        ? itemInstance.Item.GetEquipBlockReason(hero.Level, hero.ClassTags)
                        : null,
            };

            if (category?.IsConsumable() == true)
            {
                consumables.Add(item);
            }
            else
            {
                items.Add(item);
                activeWeaponBaseDamage = GetRightHandWeaponDamage(
                    item,
                    category,
                    itemInstance.Item.BaseDamage
                ) ?? activeWeaponBaseDamage;
            }
        }

        InventoryCapacity capacity = new(
            new CapacityUsage(
                inventory.CountOccupiedSlots(potions: false),
                inventory.GetCapacity(potions: false)
            ),
            new CapacityUsage(
                inventory.CountOccupiedSlots(potions: true),
                inventory.GetCapacity(potions: true)
            )
        );

        return new HeroInventory(inventory.HeroId, items, consumables, capacity)
        {
            ActiveWeaponBaseDamage = activeWeaponBaseDamage,
        };
    }

    private static int? GetRightHandWeaponDamage(
        InventoryItem item,
        ItemCategory? category,
        int baseDamage
    )
    {
        string rightHand = EquipmentSlotName.RightHand.ToCode();
        return
            category?.IsWeapon() == true && item.EquippedSlots.Any(slot => slot.Name == rightHand)
            ? Math.Max(0, baseDamage)
            : null;
    }

    private static InventorySlot ToSlot(EquipmentSlot slot) => new(slot.Id, slot.Name);

    /// <summary>
    /// Category labels are stored as codes such as <c>TWO_HANDED_SWORD</c>; unknown
    /// catalogue categories are neither consumable nor equippable.
    /// </summary>
    private static ItemCategory? TryParseCategory(string categoryLabel) =>
        Enum.TryParse(
            categoryLabel.Replace("_", string.Empty),
            ignoreCase: true,
            out ItemCategory category
        )
            ? category
            : null;
}
