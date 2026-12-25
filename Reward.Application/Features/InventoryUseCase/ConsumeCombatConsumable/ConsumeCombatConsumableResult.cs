namespace Reward.Application.Features.InventoryUseCase.ConsumeCombatConsumable;

public sealed record ConsumeCombatConsumableResult(
    Guid RunItemId,
    int RemainingQuantity,
    bool AlreadyConsumed,
    Guid? UseId = null,
    DateTimeOffset? AppliedAt = null,
    BagDebit? Debit = null
);
