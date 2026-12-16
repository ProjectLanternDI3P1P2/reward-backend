using Reward.Application.Abstractions;
using Reward.Application.Authorization;

namespace Reward.Application.Features.InventoryUseCase.RemoveItemFromInventory;

public sealed record RemoveItemFromInventoryCommand(Guid HeroId, Guid ItemInstanceId)
    : ICommand,
        IHeroOwnedRequest;
