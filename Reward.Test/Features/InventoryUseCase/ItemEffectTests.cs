using FluentAssertions;
using Reward.Domain.Entities;
using Reward.Domain.Enums;

namespace Reward.Test.Features.InventoryUseCase;

public sealed class ItemEffectTests
{
    [Theory]
    [InlineData(ConsumableEffectCode.RestoreHp, CombatModifierType.Flat, 25, 2)]
    [InlineData(ConsumableEffectCode.RegenHp, CombatModifierType.Percent, 10, 0)]
    [InlineData(ConsumableEffectCode.BuffDefense, CombatModifierType.Percent, -20, 3)]
    [InlineData(ConsumableEffectCode.RestoreHp, (CombatModifierType)0, 25, 0)]
    [InlineData((ConsumableEffectCode)6, CombatModifierType.Flat, 25, 0)]
    public void Constructor_RejectsInvalidEffect(
        ConsumableEffectCode code,
        CombatModifierType valueType,
        int value,
        int duration
    )
    {
        Action create = () => _ = new ItemEffect(code, valueType, value, duration);
        create.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Constructor_AcceptsImmediateFlatRestore()
    {
        var restore = new ItemEffect(
            ConsumableEffectCode.RestoreHp,
            CombatModifierType.Flat,
            3.5m,
            0
        );
        restore.Value.Should().Be(3.5m);
        restore.DurationTurns.Should().Be(0);
    }
}
