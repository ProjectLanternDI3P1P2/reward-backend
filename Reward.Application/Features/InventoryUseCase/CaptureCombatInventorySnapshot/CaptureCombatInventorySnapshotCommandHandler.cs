using MediatR;
using Microsoft.Extensions.Logging;
using Reward.Domain.Entities;
using Reward.Domain.Exceptions;
using Reward.Domain.Repositories;
using Reward.Domain.Services;

namespace Reward.Application.Features.InventoryUseCase.CaptureCombatInventorySnapshot;

public sealed class CaptureCombatInventorySnapshotCommandHandler(
    ICombatInventoryRepository repository,
    IClock clock,
    ILogger<CaptureCombatInventorySnapshotCommandHandler> logger
) : IRequestHandler<CaptureCombatInventorySnapshotCommand, CombatInventoryView>
{
    public async Task<CombatInventoryView> Handle(
        CaptureCombatInventorySnapshotCommand request,
        CancellationToken cancellationToken
    )
    {
        DateTimeOffset now = clock.UtcNow;
        // Every hero has a bag: one that never received an item gets its empty bag here.
        Guid inventoryId = await repository.LockInventoryAsync(request.HeroId, cancellationToken)
            ?? await repository.CreateInventoryAsync(
                Inventory.CreateEmpty(request.HeroId, now),
                cancellationToken
            );
        RunInventorySession? session = await repository.GetSessionAsync(
            inventoryId,
            request.RunId,
            cancellationToken
        );
        if (session is null)
        {
            if (await repository.SnapshotExistsAsync(inventoryId, request.RunId, cancellationToken))
            {
                throw new RunInventorySnapshotWithoutSessionException(
                    request.HeroId,
                    request.RunId
                );
            }
        }
        else
        {
            session.EnsureActive();
        }

        Inventory inventory = await repository.LoadInventoryAsync(inventoryId, cancellationToken);
        if (session is null)
        {
            session = RunInventorySession.StartCombat(inventory, request.RunId, now);
            repository.AddSession(session);
        }
        else
        {
            // Asked once per fight: loot, equipment and potions used since the last one count.
            session.Refresh(inventory, now);
        }

        return CombatInventoryView.From(
            request.HeroId,
            request.RunId,
            session,
            now,
            LogUnknownModifier
        );
    }

    private void LogUnknownModifier(Modifier modifier) =>
        logger.LogWarning(
            "Ignoring catalogue modifier {ModifierId} with stat {ModifierStat} and type {ModifierType} in combat snapshot",
            modifier.Id,
            modifier.Stat,
            modifier.Type
        );
}
