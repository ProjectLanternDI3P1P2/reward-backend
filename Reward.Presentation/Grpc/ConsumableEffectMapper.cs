using Grpc.Core;
using Reward.Application.Features.InventoryUseCase.CaptureCombatInventorySnapshot;
using Reward.Contracts.V1;
using Reward.Domain.Enums;
using DomainEffectCode = Reward.Domain.Enums.ConsumableEffectCode;
using EffectCode = Reward.Contracts.V1.ConsumableEffectCode;

namespace Reward.Presentation.Grpc;

/// <summary>Consumable effects on the wire, the same for Combat and Dungeon.</summary>
internal static class ConsumableEffectMapper
{
    public static ConsumableEffect ToContract(ConsumableEffectView effect) =>
        new()
        {
            EffectCode = effect.EffectCode switch
            {
                DomainEffectCode.RestoreHp => EffectCode.ConsumableEffectRestoreHp,
                DomainEffectCode.RestoreMana => EffectCode.ConsumableEffectRestoreMana,
                DomainEffectCode.RegenHp => EffectCode.ConsumableEffectRegenHp,
                DomainEffectCode.BuffAttack => EffectCode.ConsumableEffectBuffAttack,
                DomainEffectCode.BuffDefense => EffectCode.ConsumableEffectBuffDefense,
                _ => throw new ArgumentOutOfRangeException(nameof(effect)),
            },
            ValueType = ToContract(effect.ValueType),
            Value = (double)effect.Value,
            DurationTurns = effect.DurationTurns,
        };

    public static ModifierType ToContract(CombatModifierType type) =>
        type switch
        {
            CombatModifierType.Flat => ModifierType.Flat,
            CombatModifierType.Percent => ModifierType.Percent,
            _ => throw new ArgumentOutOfRangeException(nameof(type)),
        };

    public static DomainEffectCode ToDomain(EffectCode code) =>
        code switch
        {
            EffectCode.ConsumableEffectRestoreHp => DomainEffectCode.RestoreHp,
            EffectCode.ConsumableEffectRestoreMana => DomainEffectCode.RestoreMana,
            EffectCode.ConsumableEffectRegenHp => DomainEffectCode.RegenHp,
            EffectCode.ConsumableEffectBuffAttack => DomainEffectCode.BuffAttack,
            EffectCode.ConsumableEffectBuffDefense => DomainEffectCode.BuffDefense,
            _ => throw new RpcException(
                new Status(StatusCode.InvalidArgument, $"Unknown consumable effect '{code}'.")
            ),
        };
}
