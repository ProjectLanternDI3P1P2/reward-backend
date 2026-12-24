using Reward.Application.Abstractions;
using Reward.Application.Authorization;
using Reward.Domain.Enums;

namespace Reward.Application.Features.InventoryUseCase.ConsumeConsumable;

public sealed record ConsumeConsumableCommand(
    Guid HeroId,
    Guid ItemInstanceId,
    string IdempotencyKey,
    IReadOnlyCollection<ConsumableEffectCode> UsefulEffects,
    Guid? RunId = null,
    Guid? UseId = null,
    Guid? PlayerId = null
) : ICommand<ConsumeConsumableResult>, IHeroOwnedRequest;
