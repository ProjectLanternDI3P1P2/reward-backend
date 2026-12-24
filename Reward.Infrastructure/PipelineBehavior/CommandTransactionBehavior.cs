using MediatR;
using Microsoft.EntityFrameworkCore;
using Reward.Application.Abstractions;
using Reward.Application.Features.ChestUseCase.ClaimChestContents;
using Reward.Domain.Exceptions;
using Reward.Infrastructure.Evidence;
using Reward.Infrastructure.Persistence;
using Reward.Infrastructure.Persistence.Repositories;

namespace Reward.Infrastructure.PipelineBehavior;

public sealed class CommandTransactionBehavior<TRequest, TResponse>(
    RewardDbContext dbContext,
    InventoryJournal? journal = null
) : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(next);

        if (request is not ICommand)
        {
            return await next(cancellationToken);
        }

        if (!dbContext.Database.IsRelational())
        {
            TResponse response = await next(cancellationToken);
            await dbContext.SaveChangesAsync(cancellationToken);
            return response;
        }

        await using var transaction = await dbContext.Database.BeginTransactionAsync(
            cancellationToken
        );
        var evidence = dbContext.Database.IsNpgsql() ? journal : null;
        if (
            evidence != null
            && await evidence.BeforeAsync(request, cancellationToken) is TResponse replay
        )
        {
            await transaction.CommitAsync(cancellationToken);
            return replay;
        }
        TResponse transactionalResponse;
        const string claimSavepoint = "claim_contents";
        if (request is ClaimChestContentsCommand claim && evidence != null)
        {
            // Hold the generation lock across a rollback of the transfer, including
            // any future intermediate SaveChanges in the command handler.
            await new ChestLootRepository(dbContext).AcquireGenerationLockAsync(
                claim.DungeonRunId,
                claim.ChestId,
                cancellationToken
            );
            await transaction.CreateSavepointAsync(claimSavepoint, cancellationToken);
        }
        try
        {
            transactionalResponse = await next(cancellationToken);
        }
        catch (InventoryCapacityExceededException)
            when (request is ClaimChestContentsCommand && evidence != null)
        {
            await transaction.RollbackToSavepointAsync(claimSavepoint, cancellationToken);
            dbContext.ChangeTracker.Clear();
            await evidence.ClaimAsync(
                (ClaimChestContentsCommand)(object)request,
                null,
                cancellationToken
            );
            await transaction.CommitAsync(cancellationToken);
            throw;
        }
        if (evidence != null)
            transactionalResponse = await evidence.AfterAsync(
                request,
                transactionalResponse,
                cancellationToken
            );
        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return transactionalResponse;
    }
}
