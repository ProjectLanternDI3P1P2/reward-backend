using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using MediatR;
using Reward.Application.Features.InventoryUseCase.CaptureCombatInventorySnapshot;
using Reward.Application.Features.InventoryUseCase.ConsumeCombatConsumable;
using Reward.Contracts.V1;
using Reward.Domain.Enums;

namespace Reward.Presentation.Grpc.Services;

/// <summary>Exposes run inventory snapshots and consumable use to the Combat service.</summary>
public sealed class CombatInventoryGrpcService(ISender sender)
    : RewardCombatService.RewardCombatServiceBase
{
    /// <summary>Captures the run inventory, up to date with the bag of the hero.</summary>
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
            request.IdempotencyKey,
            request.HasCombatId ? ParseGuid(request.CombatId, "combat_id") : null,
            request.HasUseId ? ParseGuid(request.UseId, "use_id") : null,
            request.HasActionId ? ParseGuid(request.ActionId, "action_id") : null,
            request.HasPlayerId ? ParseGuid(request.PlayerId, "player_id") : null
        );

    internal static EquipmentPower ToPower(Reward.Domain.Services.PowerSpec p) =>
        new()
        {
            CatalogueCode = p.CatalogueCode,
            Name = p.Name,
            Description = p.Description,
            Trigger = p.Trigger,
            Operation = p.Operation,
            Amount = p.Amount,
            Threshold = p.Threshold,
            ChancePercent = p.ChancePercent,
            CooldownRounds = p.CooldownRounds,
            Duration = p.Duration,
            MaxStacks = p.MaxStacks,
        };

    private static CombatInventorySnapshot ToReply(CombatInventoryView inventory)
    {
        var reply = new CombatInventorySnapshot
        {
            HeroId = inventory.HeroId.ToString(),
            RunId = inventory.RunId.ToString(),
            CapturedAt = Timestamp.FromDateTimeOffset(inventory.CapturedAt),
            EquipmentLook = new CombatEquipmentLook(),
        };
        if (inventory.ActiveWeapon is { } weapon)
        {
            reply.ActiveWeapon = ToWeapon(weapon);
        }

        reply.Powers.AddRange(inventory.Powers.Select(ToPower));
        reply.Consumables.AddRange(inventory.Consumables.Select(ToConsumable));
        reply.EquipmentModifiers.AddRange(inventory.EquipmentModifiers.Select(ToEquipmentModifier));
        reply.EquipmentLook.Items.AddRange(
            inventory.EquipmentLook.Select(item => new CombatEquippedItem
            {
                Type = item.Type,
                Name = item.Name,
                Rarity = item.Rarity,
                VisualKey = item.VisualKey,
            })
        );
        return reply;
    }

    private static ConsumeCombatConsumableReply ToReply(ConsumeCombatConsumableResult result) =>
        new()
        {
            RunItemId = result.RunItemId.ToString(),
            RemainingQuantity = result.RemainingQuantity,
            UseId = result.UseId?.ToString() ?? string.Empty,
            AppliedAt = result.AppliedAt is { } at ? Timestamp.FromDateTimeOffset(at) : null,
        };

    private static CombatWeapon ToWeapon(CombatWeaponView view)
    {
        var weapon = new CombatWeapon
        {
            RunItemId = view.RunItemId.ToString(),
            ItemId = view.ItemId.ToString(),
            Name = view.Name,
            BaseDamage = view.BaseDamage,
            Scaling = view.Scaling is { } scale
                ? new WeaponScaling
                {
                    Strength = scale.Strength,
                    Agility = scale.Agility,
                    Intelligence = scale.Intelligence,
                    Magical = scale.Magical,
                }
                : null,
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
        consumable.Effects.AddRange(view.Effects.Select(ConsumableEffectMapper.ToContract));
        return consumable;
    }

    private static WeaponModifier ToModifier(CombatModifierView modifier) =>
        new()
        {
            Stat = modifier.Stat switch
            {
                CombatModifierStat.Attack => ModifierStat.Attack,
                CombatModifierStat.Defense => ModifierStat.Defense,
                CombatModifierStat.Speed => ModifierStat.Speed,
                CombatModifierStat.MaxHp => ModifierStat.MaxHp,
                CombatModifierStat.MaxMana => ModifierStat.MaxMana,
                CombatModifierStat.Strength => ModifierStat.Strength,
                CombatModifierStat.Endurance => ModifierStat.Endurance,
                CombatModifierStat.Agility => ModifierStat.Agility,
                CombatModifierStat.Intelligence => ModifierStat.Intelligence,
                CombatModifierStat.MagicPower => ModifierStat.MagicPower,
                CombatModifierStat.CritChance => ModifierStat.CritChance,
                CombatModifierStat.CritDamage => ModifierStat.CritDamage,
                CombatModifierStat.Penetration => ModifierStat.Penetration,
                CombatModifierStat.LifeSteal => ModifierStat.LifeSteal,
                CombatModifierStat.Accuracy => ModifierStat.Accuracy,
                CombatModifierStat.Execution => ModifierStat.Execution,
                CombatModifierStat.MagicResistance => ModifierStat.MagicResistance,
                CombatModifierStat.BlockChance => ModifierStat.BlockChance,
                CombatModifierStat.BlockPower => ModifierStat.BlockPower,
                CombatModifierStat.Dodge => ModifierStat.Dodge,
                CombatModifierStat.HpRegen => ModifierStat.HpRegen,
                CombatModifierStat.Thorns => ModifierStat.Thorns,
                CombatModifierStat.ManaRegen => ModifierStat.ManaRegen,
                CombatModifierStat.ManaCostReduction => ModifierStat.ManaCostReduction,
                CombatModifierStat.HealingPower => ModifierStat.HealingPower,
                CombatModifierStat.HealingReceived => ModifierStat.HealingReceived,
                CombatModifierStat.Initiative => ModifierStat.Initiative,
                CombatModifierStat.StatusResistance => ModifierStat.StatusResistance,
                CombatModifierStat.EffectDuration => ModifierStat.EffectDuration,
                _ => throw new ArgumentOutOfRangeException(nameof(modifier)),
            },
            Type = ConsumableEffectMapper.ToContract(modifier.Type),
            Value = (double)modifier.Value,
        };

    private static Guid ParseGuid(string value, string field) =>
        Guid.TryParse(value, out Guid guid) ? guid : throw Invalid($"{field} must be a GUID.");

    private static RpcException Invalid(string detail) =>
        new(new Status(StatusCode.InvalidArgument, detail));
}
