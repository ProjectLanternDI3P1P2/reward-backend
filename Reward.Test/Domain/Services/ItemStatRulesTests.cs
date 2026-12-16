using FluentAssertions;
using Reward.Domain.Enums;
using Reward.Domain.Services;

namespace Reward.Test.Domain.Services;

public sealed class ItemStatRulesTests
{
    [Theory]
    [InlineData(ItemCategory.Weapon)]
    [InlineData(ItemCategory.Sword)]
    [InlineData(ItemCategory.TwoHandedSword)]
    [InlineData(ItemCategory.Armor)]
    [InlineData(ItemCategory.Shield)]
    [InlineData(ItemCategory.Ring)]
    [InlineData(ItemCategory.Amulet)]
    public void For_EquippableItem_GivesAtLeastOnePositiveStat(ItemCategory category)
    {
        ItemStatRules.For(category, 1).Should().Contain(stat => stat.Value > 0);
    }

    [Theory]
    [InlineData(ItemCategory.Potion)]
    [InlineData(ItemCategory.Vial)]
    public void For_Consumable_GivesNoStat(ItemCategory category)
    {
        ItemStatRules.For(category, 5).Should().BeEmpty();
    }

    [Fact]
    public void For_RarerItem_GivesMore()
    {
        decimal common = ItemStatRules.For(ItemCategory.Sword, 1).Sum(stat => stat.Value);
        decimal legendary = ItemStatRules.For(ItemCategory.Sword, 5).Sum(stat => stat.Value);

        legendary.Should().BeGreaterThan(common);
    }

    [Fact]
    public void For_UsesCombatStatNames()
    {
        string[] combatStats =
        [
            ItemStatRules.MaxHp,
            ItemStatRules.MaxMana,
            ItemStatRules.Attack,
            ItemStatRules.Defense,
            ItemStatRules.Speed,
        ];

        Enum.GetValues<ItemCategory>()
            .SelectMany(category => ItemStatRules.For(category, 3))
            .Select(stat => stat.Stat)
            .Should()
            .OnlyContain(stat => combatStats.Contains(stat));
    }
}
