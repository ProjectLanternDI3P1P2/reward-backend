using Reward.Application.Abstractions;
using Reward.Application.Authorization;

namespace Reward.Application.Features.InventoryUseCase.UnequipItem;

public sealed record UnequipItemCommand(Guid HeroId, Guid ItemInstanceId)
    : ICommand,
        IHeroOwnedRequest;
