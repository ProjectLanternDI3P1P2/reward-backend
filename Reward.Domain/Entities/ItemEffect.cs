using Reward.Domain.Enums;

namespace Reward.Domain.Entities;

public sealed class ItemEffect
{
    private ItemEffect() { }

    public ItemEffect(
        ConsumableEffectCode effectCode,
        CombatModifierType valueType,
        decimal value,
        int durationTurns
    )
    {
        bool hasMagnitude =
            valueType is CombatModifierType.Flat or CombatModifierType.Percent && value > 0;
        bool valid = effectCode switch
        {
            ConsumableEffectCode.RestoreHp or ConsumableEffectCode.RestoreMana => hasMagnitude
                && durationTurns == 0,
            ConsumableEffectCode.RegenHp
            or ConsumableEffectCode.BuffAttack
            or ConsumableEffectCode.BuffDefense => hasMagnitude && durationTurns > 0,
            ConsumableEffectCode.CurePoison => valueType == CombatModifierType.Unspecified
                && value == 0
                && durationTurns == 0,
            _ => false,
        };
        if (!valid)
        {
            throw new ArgumentException(
                "The effect's value type, magnitude or duration is invalid for its code."
            );
        }

        Id = Guid.NewGuid();
        EffectCode = effectCode;
        ValueType = valueType;
        Value = value;
        DurationTurns = durationTurns;
    }

    public Guid Id { get; private set; }
    public Guid ItemId { get; private set; }
    public ConsumableEffectCode EffectCode { get; private set; }
    public CombatModifierType ValueType { get; private set; }
    public decimal Value { get; private set; }
    public int DurationTurns { get; private set; }
}
