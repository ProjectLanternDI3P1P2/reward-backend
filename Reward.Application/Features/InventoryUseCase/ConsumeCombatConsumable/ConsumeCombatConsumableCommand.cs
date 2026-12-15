using Reward.Application.Abstractions;

namespace Reward.Application.Features.InventoryUseCase.ConsumeCombatConsumable;

public sealed record ConsumeCombatConsumableCommand(
    Guid HeroId,
    Guid RunId,
    Guid RunItemId,
    string IdempotencyKey
) : ICommand<ConsumeCombatConsumableResult>;
