using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using MediatR;
using Reward.Application.Features.InventoryUseCase.CombatInventory;
using Reward.Contracts.V1;
using Reward.Domain.Enums;
using DomainEffectCode = Reward.Domain.Enums.ConsumableEffectCode;
using EffectCode = Reward.Contracts.V1.ConsumableEffectCode;

namespace Reward.Presentation.Grpc.Services;

public sealed class CombatInventoryGrpcService(ISender sender)
    : RewardCombatService.RewardCombatServiceBase
{
    public override async Task<CombatInventorySnapshot> GetCombatInventorySnapshot(
        GetCombatInventorySnapshotRequest request,
        ServerCallContext context
    )
    {
        CombatInventoryView inventory = await sender.Send<CombatInventoryView>(
            new GetCombatInventorySnapshotCommand(
                ParseId(request.HeroId, "hero_id"),
                ParseId(request.RunId, "run_id")
            ),
            context.CancellationToken
        );
        var reply = new CombatInventorySnapshot
        {
            HeroId = inventory.HeroId.ToString(),
            RunId = inventory.RunId.ToString(),
            CapturedAt = Timestamp.FromDateTimeOffset(inventory.CapturedAt),
        };
        if (inventory.ActiveWeapon is { } weapon)
        {
            var activeWeapon = new CombatWeapon
            {
                ItemId = weapon.ItemId.ToString(),
                Name = weapon.Name,
                BaseDamage = weapon.BaseDamage,
            };
            if (weapon.ItemInstanceId is Guid instanceId)
            {
                activeWeapon.ItemInstanceId = instanceId.ToString();
            }

            activeWeapon.Modifiers.AddRange(weapon.Modifiers.Select(MapModifier));
            reply.ActiveWeapon = activeWeapon;
        }

        reply.Consumables.AddRange(inventory.Consumables.Select(MapConsumable));
        reply.EquipmentModifiers.AddRange(
            inventory.EquipmentModifiers.Select(MapEquipmentModifier)
        );
        return reply;
    }

    public override async Task<ConsumeCombatConsumableReply> ConsumeCombatConsumable(
        ConsumeCombatConsumableRequest request,
        ServerCallContext context
    )
    {
        CombatConsumableConsumption result = await sender.Send<CombatConsumableConsumption>(
            new ConsumeCombatConsumableCommand(
                ParseId(request.HeroId, "hero_id"),
                ParseId(request.RunId, "run_id"),
                ParseId(request.RunItemId, "run_item_id"),
                request.IdempotencyKey
            ),
            context.CancellationToken
        );
        return new ConsumeCombatConsumableReply
        {
            RunItemId = result.RunItemId.ToString(),
            RemainingQuantity = result.RemainingQuantity,
        };
    }

    private static Guid ParseId(string value, string field) =>
        Guid.TryParse(value, out Guid id)
            ? id
            : throw new RpcException(
                new Status(StatusCode.InvalidArgument, $"{field} must be a GUID.")
            );

    private static CombatEquipmentModifier MapEquipmentModifier(CombatEquipmentModifierView view)
    {
        var modifier = new CombatEquipmentModifier
        {
            ItemId = view.ItemId.ToString(),
            RunItemId = view.RunItemId.ToString(),
            Modifier = MapModifier(view.Modifier),
        };
        if (view.ItemInstanceId is Guid instanceId)
        {
            modifier.ItemInstanceId = instanceId.ToString();
        }

        return modifier;
    }

    private static CombatConsumable MapConsumable(CombatConsumableView item)
    {
        var consumable = new CombatConsumable
        {
            RunItemId = item.RunItemId.ToString(),
            ItemId = item.ItemId.ToString(),
            Name = item.Name,
            Category = item.Category,
            Quantity = item.Quantity,
        };
        consumable.Effects.AddRange(
            item.Effects.Select(effect => new ConsumableEffect
            {
                EffectCode = effect.EffectCode switch
                {
                    DomainEffectCode.RestoreHp => EffectCode.ConsumableEffectRestoreHp,
                    DomainEffectCode.RestoreMana => EffectCode.ConsumableEffectRestoreMana,
                    DomainEffectCode.RegenHp => EffectCode.ConsumableEffectRegenHp,
                    DomainEffectCode.BuffAttack => EffectCode.ConsumableEffectBuffAttack,
                    DomainEffectCode.BuffDefense => EffectCode.ConsumableEffectBuffDefense,
                    DomainEffectCode.CurePoison => EffectCode.ConsumableEffectCurePoison,
                    _ => throw new ArgumentOutOfRangeException(nameof(effect)),
                },
                ValueType = MapModifierType(effect.ValueType),
                Value = (double)effect.Value,
                DurationTurns = effect.DurationTurns,
            })
        );
        return consumable;
    }

    private static WeaponModifier MapModifier(CombatModifierView modifier) =>
        new()
        {
            Stat = modifier.Stat switch
            {
                CombatModifierStat.Attack => ModifierStat.Attack,
                CombatModifierStat.Defense => ModifierStat.Defense,
                CombatModifierStat.Speed => ModifierStat.Speed,
                _ => throw new ArgumentOutOfRangeException(nameof(modifier)),
            },
            Type = MapModifierType(modifier.Type),
            Value = (double)modifier.Value,
        };

    private static ModifierType MapModifierType(CombatModifierType type) =>
        type switch
        {
            CombatModifierType.Unspecified => ModifierType.Unspecified,
            CombatModifierType.Flat => ModifierType.Flat,
            CombatModifierType.Percent => ModifierType.Percent,
            _ => throw new ArgumentOutOfRangeException(nameof(type)),
        };
}
