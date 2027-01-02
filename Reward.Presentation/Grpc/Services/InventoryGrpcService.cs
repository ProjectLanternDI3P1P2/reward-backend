using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using MediatR;
using Reward.Application.Features.InventoryUseCase.ConsumeConsumable;
using Reward.Application.Features.InventoryUseCase.GetActiveEquipment;
using Reward.Application.Features.InventoryUseCase.GetHeroInventory;
using Reward.Application.Features.InventoryUseCase.RefillRunFlasks;
using Reward.Contracts.V1;
using Reward.Infrastructure.Evidence;

namespace Reward.Presentation.Grpc.Services;

/// <summary>Exposes the versioned inventory contract to other backend services.</summary>
public sealed class InventoryGrpcService(ISender sender, InventoryBoundary boundary)
    : RewardInventoryService.RewardInventoryServiceBase
{
    public override async Task<OpenRunInventoryReply> OpenRunInventory(
        OpenRunInventoryRequest request,
        ServerCallContext context
    ) =>
        new()
        {
            Opened = await boundary.OpenAsync(
                ParseGuid(request.RunId, "run_id"),
                ParseGuid(request.HeroId, "hero_id"),
                ParseGuid(request.PlayerId, "player_id"),
                Instant(request.StartedAt),
                request.HasClassCode ? request.ClassCode : null,
                context.CancellationToken
            ),
        };

    public override async Task<CloseRunInventoryReply> CloseRunInventory(
        CloseRunInventoryRequest request,
        ServerCallContext context
    ) =>
        new()
        {
            Closed = await boundary.CloseAsync(
                ParseGuid(request.RunId, "run_id"),
                ParseGuid(request.HeroId, "hero_id"),
                ParseGuid(request.PlayerId, "player_id"),
                Instant(request.EndedAt),
                1,
                context.CancellationToken
            ),
        };

    private static DateTimeOffset Instant(Timestamp? value)
    {
        try
        {
            if (value != null)
                return value.ToDateTimeOffset();
        }
        catch (InvalidOperationException) { }
        throw new RpcException(
            new Status(StatusCode.InvalidArgument, "A valid boundary timestamp is required.")
        );
    }

    public override async Task<HeroInventoryReply> GetHeroInventory(
        GetHeroInventoryRequest request,
        ServerCallContext context
    )
    {
        if (!Guid.TryParse(request.HeroId, out Guid heroId))
        {
            throw new RpcException(
                new Status(StatusCode.InvalidArgument, "hero_id must be a GUID.")
            );
        }

        HeroInventory inventory = await sender.Send(
            new GetHeroInventoryQuery(heroId),
            context.CancellationToken
        ) ?? throw new RpcException(new Status(StatusCode.NotFound, "Hero inventory not found."));

        var reply = new HeroInventoryReply { HeroId = inventory.HeroId.ToString() };
        reply.Items.AddRange(inventory.Items.Select(MapItem));
        reply.Consumables.AddRange(inventory.Consumables.Select(MapItem));
        return reply;
    }

    public override async Task<ActiveEquipmentReply> GetActiveEquipment(
        GetActiveEquipmentRequest request,
        ServerCallContext context
    )
    {
        if (!Guid.TryParse(request.HeroId, out Guid heroId))
        {
            throw new RpcException(
                new Status(StatusCode.InvalidArgument, "hero_id must be a GUID.")
            );
        }

        ActiveEquipment equipment = await sender.Send(
            new GetActiveEquipmentQuery(heroId),
            context.CancellationToken
        ) ?? throw new RpcException(new Status(StatusCode.NotFound, "Hero inventory not found."));

        var reply = new ActiveEquipmentReply
        {
            HeroId = equipment.HeroId.ToString(),
            ActiveWeaponBaseDamage = equipment.ActiveWeaponBaseDamage,
        };
        reply.Slots.AddRange(
            equipment.Slots.Select(slot =>
            {
                var result = new Reward.Contracts.V1.ActiveEquipmentSlot
                {
                    SlotId = slot.SlotId.ToString(),
                    SlotName = slot.SlotName,
                };

                if (slot.EquippedItem is not null)
                {
                    result.EquippedItem = MapEquippedItem(slot.EquippedItem);
                }

                return result;
            })
        );
        return reply;
    }

    /// <summary>Consumes one unit for Dungeon, or returns the result of an earlier use with the same key.</summary>
    public override async Task<UseRunConsumableReply> UseRunConsumable(
        UseRunConsumableRequest request,
        ServerCallContext context
    )
    {
        ConsumeConsumableResult result = await sender.Send<ConsumeConsumableResult>(
            new ConsumeConsumableCommand(
                ParseGuid(request.HeroId, "hero_id"),
                ParseGuid(request.ItemInstanceId, "item_instance_id"),
                request.IdempotencyKey,
                request.UsefulEffects.Select(ConsumableEffectMapper.ToDomain).ToList(),
                request.HasRunId ? ParseGuid(request.RunId, "run_id") : null,
                request.HasUseId ? ParseGuid(request.UseId, "use_id") : null,
                request.HasPlayerId ? ParseGuid(request.PlayerId, "player_id") : null
            ),
            context.CancellationToken
        );

        var reply = new UseRunConsumableReply
        {
            ItemInstanceId = result.ItemInstanceId.ToString(),
            RemainingQuantity = result.RemainingQuantity,
            AlreadyUsed = result.AlreadyConsumed,
            UseId = result.UseId?.ToString() ?? string.Empty,
            AppliedAt = result.AppliedAt is { } at ? Timestamp.FromDateTimeOffset(at) : null,
        };
        reply.Effects.AddRange(result.Effects.Select(ConsumableEffectMapper.ToContract));
        return reply;
    }

    /// <summary>Gives a hero entering a run its flasks back, once per run.</summary>
    public override async Task<RefillRunFlasksReply> RefillRunFlasks(
        RefillRunFlasksRequest request,
        ServerCallContext context
    )
    {
        bool refilled = await sender.Send<bool>(
            new RefillRunFlasksCommand(
                ParseGuid(request.HeroId, "hero_id"),
                ParseGuid(request.RunId, "run_id"),
                request.ClassCode,
                request.HasPlayerId ? ParseGuid(request.PlayerId, "player_id") : null
            ),
            context.CancellationToken
        );
        return new RefillRunFlasksReply { Refilled = refilled };
    }

    private static Guid ParseGuid(string value, string field) =>
        Guid.TryParse(value, out Guid guid) && guid != Guid.Empty
            ? guid
            : throw new RpcException(
                new Status(StatusCode.InvalidArgument, $"{field} must be a GUID.")
            );

    private static Reward.Contracts.V1.InventoryItem MapItem(
        Reward.Application.Features.InventoryUseCase.GetHeroInventory.InventoryItem item
    ) =>
        new()
        {
            Id = item.Id.ToString(),
            Type = item.Type,
            Name = item.Name,
            Rarity = item.Rarity,
            VisualKey = item.VisualKey,
            State = item.State,
            Quantity = item.Quantity,
            IsEquipped = item.IsEquipped,
            IsReserved = item.IsReserved,
        };

    private static Reward.Contracts.V1.EquippedItem MapEquippedItem(
        Reward.Application.Features.InventoryUseCase.GetActiveEquipment.EquippedItem item
    )
    {
        var result = new Reward.Contracts.V1.EquippedItem
        {
            ItemInstanceId = item.ItemInstanceId.ToString(),
            ItemId = item.ItemId.ToString(),
            Type = item.Type,
            Name = item.Name,
            Rarity = item.Rarity,
            VisualKey = item.VisualKey,
            Power = item.Power is { } power ? CombatInventoryGrpcService.ToPower(power) : null,
            Scaling = item.Scaling is { } scale
                ? new WeaponScaling
                {
                    Strength = scale.Strength,
                    Agility = scale.Agility,
                    Intelligence = scale.Intelligence,
                    Magical = scale.Magical,
                }
                : null,
        };
        result.Modifiers.AddRange(
            item.Modifiers.Select(modifier => new Reward.Contracts.V1.CombatModifier
            {
                Name = modifier.Name,
                Stat = modifier.Stat,
                Value = (double)modifier.Value,
                Type = modifier.Type,
            })
        );
        return result;
    }
}
