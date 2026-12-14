using System.Diagnostics;
using MediatR;
using Reward.Application.Exceptions;
using Reward.Application.Features.ChestUseCase.ClaimChestContents;
using Reward.Application.Features.InventoryUseCase.AddItemToInventory;
using Reward.Application.Features.InventoryUseCase.ConsumeConsumable;
using Reward.Application.Features.InventoryUseCase.EquipItem;
using Reward.Application.Features.InventoryUseCase.RemoveItemFromInventory;
using Reward.Application.Features.InventoryUseCase.UnequipItem;
using Reward.Domain.Exceptions;

namespace Reward.Application.Observability;

/// <summary>
/// Measures every inventory action with its outcome, without touching the handlers.
/// Registered as the OUTERMOST behavior (before the command transaction), so the outcome
/// reflects what was actually committed: a concurrency failure at commit counts as an error,
/// never as a success.
/// </summary>
public sealed class InventoryMetricsBehavior<TRequest, TResponse>(RewardMetrics metrics)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(next);

        string? action = ActionOf(request);
        if (action is null)
        {
            return await next(cancellationToken);
        }

        long started = Stopwatch.GetTimestamp();
        string outcome = MetricValues.Outcome.Error;
        try
        {
            TResponse response = await next(cancellationToken);
            outcome = response switch
            {
                ConsumeConsumableResult { AlreadyConsumed: true } => MetricValues.Outcome.Replayed,
                AddItemToInventoryResult { AlreadyExists: true } => MetricValues.Outcome.Replayed,
                _ => MetricValues.Outcome.Success,
            };
            return response;
        }
        catch (Exception exception)
        {
            outcome = OutcomeOf(exception);
            throw;
        }
        finally
        {
            metrics.RecordInventoryAction(action, outcome, Stopwatch.GetElapsedTime(started));
        }
    }

    private static string? ActionOf(TRequest request) =>
        request switch
        {
            EquipItemCommand => "equip",
            UnequipItemCommand => "unequip",
            RemoveItemFromInventoryCommand => "remove",
            ConsumeConsumableCommand => "consume",
            AddItemToInventoryCommand => "add",
            ClaimChestContentsCommand => "claim_chest",
            _ => null,
        };

    // Order matters: the capacity refusal is a DomainException with its own KPI.
    private static string OutcomeOf(Exception exception) =>
        exception switch
        {
            InventoryCapacityExceededException => MetricValues.Outcome.RefusedCapacity,
            DomainException => MetricValues.Outcome.RefusedRule,
            KeyNotFoundException => MetricValues.Outcome.NotFound,
            UnauthorizedException => MetricValues.Outcome.Unauthorized,
            ExternalServiceUnavailableException => MetricValues.Outcome.DependencyUnavailable,
            _ => MetricValues.Outcome.Error,
        };
}
