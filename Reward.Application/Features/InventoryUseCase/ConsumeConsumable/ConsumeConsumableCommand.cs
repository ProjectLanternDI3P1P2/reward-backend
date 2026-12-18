using Reward.Application.Abstractions;
using Reward.Application.Authorization;
using Reward.Domain.Enums;

namespace Reward.Application.Features.InventoryUseCase.ConsumeConsumable;

public sealed record ConsumeConsumableCommand(
    Guid HeroId,
    Guid ItemInstanceId,
    string IdempotencyKey,
    IReadOnlyCollection<ConsumableEffectCode> UsefulEffects
) : ICommand<ConsumeConsumableResult>, IHeroOwnedRequest;
