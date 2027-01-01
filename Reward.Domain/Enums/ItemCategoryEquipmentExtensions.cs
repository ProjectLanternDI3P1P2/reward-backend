using Reward.Domain.Services;

namespace Reward.Domain.Enums;

/// <summary>
/// Equipment slot rules per item category, shared by the equip command and the
/// inventory read model so the player is only offered slots the command accepts.
/// </summary>
public static class ItemCategoryEquipmentExtensions
{
    /// <summary>
    /// Returns the slots an item of this category can occupy, or an empty list when
    /// the category cannot be equipped.
    /// </summary>
    public static IReadOnlyList<EquipmentSlotName> GetCompatibleSlotNames(
        this ItemCategory category,
        string? catalogueCode = null
    ) =>
        category switch
        {
            // Match this before IsWeapon so every two-handed weapon keeps both slots.
            _ when category.IsTwoHanded(catalogueCode) =>
            [
                EquipmentSlotName.RightHand,
                EquipmentSlotName.LeftHand,
            ],
            _ when category.IsWeapon() => [EquipmentSlotName.RightHand],
            ItemCategory.Shield => [EquipmentSlotName.LeftHand],
            ItemCategory.Armor => [EquipmentSlotName.Body],
            ItemCategory.Ring or ItemCategory.Amulet =>
            [
                EquipmentSlotName.Jewelry1,
                EquipmentSlotName.Jewelry2,
            ],
            _ => [],
        };

    /// <summary>A two-handed item occupies every compatible slot at once.</summary>
    public static bool IsTwoHanded(this ItemCategory category, string? catalogueCode = null) =>
        category == ItemCategory.Bow
            ? !WeaponScaling.IsShortbow(catalogueCode)
            : category is ItemCategory.TwoHandedSword or ItemCategory.Spear or ItemCategory.Halberd;

    /// <summary>All slot codes, in display order.</summary>
    public static IReadOnlyList<string> AllSlotCodes { get; } =
        Enum.GetValues<EquipmentSlotName>().Select(slot => slot.ToCode()).ToList();
}
