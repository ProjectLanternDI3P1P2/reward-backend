using MediatR;
using Reward.Application.Features.InventoryUseCase.CaptureCombatInventorySnapshot;
using Reward.Domain.Entities;
using Reward.Domain.Exceptions;
using Reward.Domain.Repositories;
using Reward.Domain.Services;

namespace Reward.Application.Features.InventoryUseCase.ConsumeCombatConsumable;

public sealed class ConsumeCombatConsumableCommandHandler(
    ICombatInventoryRepository repository,
    IInventoryRepository inventoryRepository,
    IClock clock
) : IRequestHandler<ConsumeCombatConsumableCommand, ConsumeCombatConsumableResult>
{
    public async Task<ConsumeCombatConsumableResult> Handle(
        ConsumeCombatConsumableCommand request,
        CancellationToken cancellationToken
    )
    {
        Guid inventoryId = await repository.LockInventoryAsync(request.HeroId, cancellationToken)
            ?? throw new KeyNotFoundException(
                $"Inventory for hero '{request.HeroId}' was not found."
            );
        RunInventorySession session = await repository.GetSessionAsync(
            inventoryId,
            request.RunId,
            cancellationToken
        ) ?? throw new RunInventorySessionNotFoundException(request.HeroId, request.RunId);

        RunConsumableUse? existing = await repository.LockAndGetUseAsync(
            request.IdempotencyKey,
            cancellationToken
        );
        if (existing is not null)
        {
            if (
                existing.RunInventorySessionId != session.Id
                || existing.RunItemStateId != request.RunItemId
            )
            {
                throw new ConsumptionIdempotencyKeyConflictException();
            }

            return new ConsumeCombatConsumableResult(
                existing.RunItemStateId,
                existing.RemainingQuantity,
                AlreadyConsumed: true
            );
        }

        session.EnsureActive();
        RunItemState item = session.ItemStates.SingleOrDefault(x => x.Id == request.RunItemId)
            ?? throw new RunItemNotInSessionException(request.RunItemId, session.Id);
        DateTimeOffset now = clock.UtcNow;
        item.Consume(now);

        // The run item is a copy: the unit drunk in the fight also leaves the bag for good.
        Inventory inventory = await inventoryRepository.GetByHeroIdForUpdateAsync(
            request.HeroId,
            cancellationToken
        )
            ?? throw new KeyNotFoundException(
                $"Inventory for hero '{request.HeroId}' was not found."
            );
        var held = BagConsumption.GetConsumable(inventory, item.ItemInstanceId);
        int remaining = BagConsumption.TakeUnit(
            inventoryRepository,
            request.HeroId,
            held,
            request.IdempotencyKey,
            now
        );

        session.UpdatedAt = now;
        repository.AddUse(
            new RunConsumableUse
            {
                IdempotencyKey = request.IdempotencyKey,
                RunInventorySessionId = session.Id,
                RunItemStateId = item.Id,
                RemainingQuantity = item.Quantity,
                CreatedAt = now,
            }
        );
        return new ConsumeCombatConsumableResult(
            item.Id,
            item.Quantity,
            AlreadyConsumed: false,
            Debit: request.UseId.HasValue
                ? new BagDebit(
                    held.ItemId,
                    held.Id,
                    remaining,
                    ConsumableEffectView.From(held.Item),
                    now
                )
                : null
        );
    }
}
