using Reward.Application.Abstractions;

namespace Reward.Application.Features.InventoryUseCase.CombatInventory;

public sealed record ConsumeCombatConsumableCommand(
    Guid HeroId,
    Guid RunId,
    Guid RunItemId,
    string IdempotencyKey
) : ICommand<CombatConsumableConsumption>;

public sealed record CombatConsumableConsumption(Guid RunItemId, int RemainingQuantity);
