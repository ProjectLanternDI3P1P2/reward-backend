using Reward.Application.Abstractions;
using Reward.Application.Authorization;

namespace Reward.Application.Features.InventoryUseCase.ConsumeConsumable;

public sealed record ConsumeConsumableCommand(
    Guid HeroId,
    Guid ItemInstanceId,
    string IdempotencyKey
) : ICommand<ConsumeConsumableResult>, IHeroOwnedRequest;
