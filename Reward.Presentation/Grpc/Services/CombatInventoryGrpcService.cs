using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using MediatR;
using Reward.Application.Features.InventoryUseCase.CaptureCombatInventorySnapshot;
using Reward.Application.Features.InventoryUseCase.ConsumeCombatConsumable;
using Reward.Contracts.V1;
using Reward.Domain.Enums;
using DomainEffectCode = Reward.Domain.Enums.ConsumableEffectCode;
using EffectCode = Reward.Contracts.V1.ConsumableEffectCode;

namespace Reward.Presentation.Grpc.Services;

/// <summary>Exposes run inventory snapshots and consumable use to the Combat service.</summary>
public sealed class CombatInventoryGrpcService(ISender sender)
    : RewardCombatService.RewardCombatServiceBase
{
    /// <summary>Captures the first run inventory or reads the existing run state.</summary>
    public override async Task<CombatInventorySnapshot> GetCombatInventorySnapshot(
        GetCombatInventorySnapshotRequest request,
        ServerCallContext context
    )
    {
        CombatInventoryView inventory = await sender.Send<CombatInventoryView>(
            ToCommand(request),
            context.CancellationToken
        );
        return ToReply(inventory);
    }

    /// <summary>Consumes a run item or returns the result of an earlier request with the same key.</summary>
    public override async Task<ConsumeCombatConsumableReply> ConsumeCombatConsumable(
        ConsumeCombatConsumableRequest request,
        ServerCallContext context
    )
    {
        ConsumeCombatConsumableResult result = await sender.Send<ConsumeCombatConsumableResult>(
            ToCommand(request),
            context.CancellationToken
        );
        return ToReply(result);
    }

    private static CaptureCombatInventorySnapshotCommand ToCommand(
        GetCombatInventorySnapshotRequest request
    ) => new(ParseGuid(request.HeroId, "hero_id"), ParseGuid(request.RunId, "run_id"));

    private static ConsumeCombatConsumableCommand ToCommand(
        ConsumeCombatConsumableRequest request
    ) =>
        new(
            ParseGuid(request.HeroId, "hero_id"),
            ParseGuid(request.RunId, "run_id"),
            ParseGuid(request.RunItemId, "run_item_id"),
            request.IdempotencyKey
        );

    private static CombatInventorySnapshot ToReply(CombatInventoryView inventory)
    {
        var reply = new CombatInventorySnapshot
        {
            HeroId = inventory.HeroId.ToString(),
            RunId = inventory.RunId.ToString(),
            CapturedAt = Timestamp.FromDateTimeOffset(inventory.CapturedAt),
        };
        if (inventory.ActiveWeapon is { } weapon)
        {
            reply.ActiveWeapon = ToWeapon(weapon);
        }

        reply.Consumables.AddRange(inventory.Consumables.Select(ToConsumable));
        reply.EquipmentModifiers.AddRange(inventory.EquipmentModifiers.Select(ToEquipmentModifier));
        return reply;
    }

    private static ConsumeCombatConsumableReply ToReply(ConsumeCombatConsumableResult result) =>
        new()
        {
            RunItemId = result.RunItemId.ToString(),
            RemainingQuantity = result.RemainingQuantity,
        };

    private static CombatWeapon ToWeapon(CombatWeaponView view)
    {
        var weapon = new CombatWeapon
        {
            RunItemId = view.RunItemId.ToString(),
            ItemId = view.ItemId.ToString(),
            Name = view.Name,
            BaseDamage = view.BaseDamage,
        };
        if (view.ItemInstanceId is Guid instanceId)
        {
            weapon.ItemInstanceId = instanceId.ToString();
        }

        weapon.Modifiers.AddRange(view.Modifiers.Select(ToModifier));
        return weapon;
    }

    private static CombatEquipmentModifier ToEquipmentModifier(CombatEquipmentModifierView view)
    {
        var modifier = new CombatEquipmentModifier
        {
            ItemId = view.ItemId.ToString(),
            RunItemId = view.RunItemId.ToString(),
            Modifier = ToModifier(view.Modifier),
        };
        if (view.ItemInstanceId is Guid instanceId)
        {
            modifier.ItemInstanceId = instanceId.ToString();
        }

        return modifier;
    }

    private static CombatConsumable ToConsumable(CombatConsumableView view)
    {
        var consumable = new CombatConsumable
        {
            RunItemId = view.RunItemId.ToString(),
            ItemId = view.ItemId.ToString(),
            Name = view.Name,
            Category = view.Category,
            Quantity = view.Quantity,
        };
        consumable.Effects.AddRange(
            view.Effects.Select(effect => new ConsumableEffect
            {
                EffectCode = ToEffectCode(effect.EffectCode),
                ValueType = ToModifierType(effect.ValueType),
                Value = (double)effect.Value,
                DurationTurns = effect.DurationTurns,
            })
        );
        return consumable;
    }

    private static EffectCode ToEffectCode(DomainEffectCode code) =>
        code switch
        {
            DomainEffectCode.RestoreHp => EffectCode.ConsumableEffectRestoreHp,
            DomainEffectCode.RestoreMana => EffectCode.ConsumableEffectRestoreMana,
            DomainEffectCode.RegenHp => EffectCode.ConsumableEffectRegenHp,
            DomainEffectCode.BuffAttack => EffectCode.ConsumableEffectBuffAttack,
            DomainEffectCode.BuffDefense => EffectCode.ConsumableEffectBuffDefense,
            _ => throw new ArgumentOutOfRangeException(nameof(code), code, null),
        };

    private static WeaponModifier ToModifier(CombatModifierView modifier) =>
        new()
        {
            Stat = modifier.Stat switch
            {
                CombatModifierStat.Attack => ModifierStat.Attack,
                CombatModifierStat.Defense => ModifierStat.Defense,
                CombatModifierStat.Speed => ModifierStat.Speed,
                _ => throw new ArgumentOutOfRangeException(nameof(modifier)),
            },
            Type = ToModifierType(modifier.Type),
            Value = (double)modifier.Value,
        };

    private static ModifierType ToModifierType(CombatModifierType type) =>
        type switch
        {
            CombatModifierType.Flat => ModifierType.Flat,
            CombatModifierType.Percent => ModifierType.Percent,
            _ => throw new ArgumentOutOfRangeException(nameof(type)),
        };

    private static Guid ParseGuid(string value, string field) =>
        Guid.TryParse(value, out Guid guid) ? guid : throw Invalid($"{field} must be a GUID.");

    private static RpcException Invalid(string detail) =>
        new(new Status(StatusCode.InvalidArgument, detail));
}
