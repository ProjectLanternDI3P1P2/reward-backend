using Reward.Application.Features.InventoryUseCase.CaptureCombatInventorySnapshot;

namespace Reward.Application.Features.InventoryUseCase.ConsumeConsumable;

public sealed record ConsumeConsumableResult(
    Guid ItemInstanceId,
    int RemainingQuantity,
    bool AlreadyConsumed,
    IReadOnlyList<ConsumableEffectView> Effects,
    Guid? UseId = null,
    DateTimeOffset? AppliedAt = null,
    BagDebit? Debit = null
);
