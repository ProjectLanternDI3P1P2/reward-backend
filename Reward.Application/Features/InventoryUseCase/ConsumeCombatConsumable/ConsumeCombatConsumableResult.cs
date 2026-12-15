namespace Reward.Application.Features.InventoryUseCase.ConsumeCombatConsumable;

public sealed record ConsumeCombatConsumableResult(
    Guid RunItemId,
    int RemainingQuantity,
    bool AlreadyConsumed
);
