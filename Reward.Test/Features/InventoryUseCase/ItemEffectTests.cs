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
    [InlineData(ConsumableEffectCode.CurePoison, CombatModifierType.Flat, 0, 0)]
    [InlineData((ConsumableEffectCode)99, CombatModifierType.Flat, 25, 0)]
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
    public void Constructor_AcceptsFlatRestoreAndImmediateAntidote()
    {
        var restore = new ItemEffect(
            ConsumableEffectCode.RestoreHp,
            CombatModifierType.Flat,
            3.5m,
            0
        );
        restore.Value.Should().Be(3.5m);
        restore.DurationTurns.Should().Be(0);

        var cure = new ItemEffect(
            ConsumableEffectCode.CurePoison,
            CombatModifierType.Unspecified,
            0,
            0
        );
        cure.ValueType.Should().Be(CombatModifierType.Unspecified);
        cure.Value.Should().Be(0);
        cure.DurationTurns.Should().Be(0);
    }
}
