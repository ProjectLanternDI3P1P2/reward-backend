using FluentAssertions;
using Reward.Domain.Enums;

namespace Reward.Test.Domain.Enums;

public sealed class ItemCategoryEquipmentExtensionsTests
{
    [Theory]
    [InlineData(ItemCategory.Sword, new[] { EquipmentSlotName.RightHand })]
    [InlineData(
        ItemCategory.TwoHandedSword,
        new[] { EquipmentSlotName.RightHand, EquipmentSlotName.LeftHand }
    )]
    [InlineData(ItemCategory.Shield, new[] { EquipmentSlotName.LeftHand })]
    [InlineData(
        ItemCategory.Bow,
        new[] { EquipmentSlotName.RightHand, EquipmentSlotName.LeftHand }
    )]
    [InlineData(
        ItemCategory.Spear,
        new[] { EquipmentSlotName.RightHand, EquipmentSlotName.LeftHand }
    )]
    [InlineData(
        ItemCategory.Halberd,
        new[] { EquipmentSlotName.RightHand, EquipmentSlotName.LeftHand }
    )]
    [InlineData(ItemCategory.Armor, new[] { EquipmentSlotName.Body })]
    [InlineData(
        ItemCategory.Ring,
        new[] { EquipmentSlotName.Jewelry1, EquipmentSlotName.Jewelry2 }
    )]
    [InlineData(
        ItemCategory.Amulet,
        new[] { EquipmentSlotName.Jewelry1, EquipmentSlotName.Jewelry2 }
    )]
    [InlineData(ItemCategory.Potion, new EquipmentSlotName[0])]
    public void GetCompatibleSlotNames_ReturnsTheSlotsOfTheCategory(
        ItemCategory category,
        EquipmentSlotName[] expectedSlots
    ) => category.GetCompatibleSlotNames().Should().Equal(expectedSlots);

    [Fact]
    public void GetCompatibleSlotNames_EveryWeaponUsesTheRightHand() =>
        Enum.GetValues<ItemCategory>()
            .Where(category => category.IsWeapon())
            .Should()
            .OnlyContain(category =>
                category.GetCompatibleSlotNames().Contains(EquipmentSlotName.RightHand)
            );

    [Fact]
    public void IsTwoHanded_IncludesBowsAndPolearms() =>
        Enum.GetValues<ItemCategory>()
            .Where(category => category.IsTwoHanded())
            .Should()
            .BeEquivalentTo([
                ItemCategory.TwoHandedSword,
                ItemCategory.Bow,
                ItemCategory.Spear,
                ItemCategory.Halberd,
            ]);
}
