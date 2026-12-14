using MediatR;
using Reward.Domain.Entities;
using Reward.Domain.Exceptions;
using Reward.Domain.Repositories;
using Reward.Domain.Services;

namespace Reward.Application.Features.InventoryUseCase.CombatInventory;

public sealed class ConsumeCombatConsumableCommandHandler(
    ICombatInventoryRepository repository,
    IClock clock
) : IRequestHandler<ConsumeCombatConsumableCommand, CombatConsumableConsumption>
{
    public async Task<CombatConsumableConsumption> Handle(
        ConsumeCombatConsumableCommand request,
        CancellationToken cancellationToken
    )
    {
        Guid inventoryId =
            await repository.LockInventoryAsync(request.HeroId, cancellationToken)
            ?? throw new KeyNotFoundException("Hero inventory not found.");
        RunInventorySession session =
            await repository.GetSessionAsync(inventoryId, request.RunId, cancellationToken)
            ?? throw new RunInventoryException("The hero has no inventory session for this run.");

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
                throw new RunInventoryException(
                    "The idempotency key belongs to a different consumption."
                );
            }

            return new CombatConsumableConsumption(
                existing.RunItemStateId,
                existing.RemainingQuantity
            );
        }

        session.EnsureActive();
        RunItemState item =
            session.ItemStates.SingleOrDefault(x => x.Id == request.RunItemId)
            ?? throw new RunInventoryException("The run item does not belong to this session.");
        DateTimeOffset now = clock.UtcNow;
        item.Consume(now);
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
        return new CombatConsumableConsumption(item.Id, item.Quantity);
    }
}
