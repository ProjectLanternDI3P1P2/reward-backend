using MediatR;
using Reward.Application.Features.InventoryUseCase.CaptureCombatInventorySnapshot;
using Reward.Domain.Entities;
using Reward.Domain.Exceptions;
using Reward.Domain.Repositories;
using Reward.Domain.Services;

namespace Reward.Application.Features.InventoryUseCase.ConsumeConsumable;

public sealed class ConsumeConsumableCommandHandler(IInventoryRepository repository, IClock clock)
    : IRequestHandler<ConsumeConsumableCommand, ConsumeConsumableResult>
{
    public async Task<ConsumeConsumableResult> Handle(
        ConsumeConsumableCommand request,
        CancellationToken cancellationToken
    )
    {
        ConsumableUse? existing = await repository.GetConsumableUseByIdempotencyKeyAsync(
            request.IdempotencyKey,
            cancellationToken
        );
        if (existing is not null)
        {
            return Replay(existing, request);
        }

        Inventory inventory = await repository.GetByHeroIdForUpdateAsync(
            request.HeroId,
            cancellationToken
        )
            ?? throw new KeyNotFoundException(
                $"Inventory for hero '{request.HeroId}' was not found."
            );

        existing = await repository.GetConsumableUseByIdempotencyKeyAsync(
            request.IdempotencyKey,
            cancellationToken
        );
        if (existing is not null)
        {
            return Replay(existing, request);
        }

        ItemInstance itemInstance = BagConsumption.GetConsumable(inventory, request.ItemInstanceId);
        if (
            !itemInstance.Item.Effects.Any(effect =>
                request.UsefulEffects.Contains(effect.EffectCode)
            )
        )
        {
            throw new ItemNotConsumableException("This item would have no effect now.");
        }

        DateTimeOffset now = clock.UtcNow;
        int remainingQuantity = BagConsumption.TakeUnit(
            repository,
            request.HeroId,
            itemInstance,
            request.IdempotencyKey,
            now
        );
        repository.AddConsumableUse(
            new ConsumableUse
            {
                Id = Guid.NewGuid(),
                HeroId = request.HeroId,
                ItemInstanceId = remainingQuantity == 0 ? null : itemInstance.Id,
                ItemId = itemInstance.ItemId,
                IdempotencyKey = request.IdempotencyKey,
                RemainingQuantity = remainingQuantity,
                CreatedAt = now,
            }
        );
        var effects = ConsumableEffectView.From(itemInstance.Item);
        return new ConsumeConsumableResult(
            itemInstance.Id,
            remainingQuantity,
            AlreadyConsumed: false,
            effects,
            Debit: request.UseId.HasValue
                ? new BagDebit(
                    itemInstance.ItemId,
                    itemInstance.Id,
                    remainingQuantity,
                    effects,
                    now
                )
                : null
        );
    }

    private static ConsumeConsumableResult Replay(
        ConsumableUse use,
        ConsumeConsumableCommand request
    )
    {
        Guid itemInstanceId = use.ItemInstanceId ?? request.ItemInstanceId;

        // The caller heals the hero with the effects returned here: a key must not give the
        // effects of one potion to another hero or for another item.
        if (use.HeroId != request.HeroId || itemInstanceId != request.ItemInstanceId)
        {
            throw new ConsumptionIdempotencyKeyConflictException();
        }

        return new ConsumeConsumableResult(
            itemInstanceId,
            use.RemainingQuantity,
            AlreadyConsumed: true,
            use.Item is null ? [] : ConsumableEffectView.From(use.Item)
        );
    }
}
