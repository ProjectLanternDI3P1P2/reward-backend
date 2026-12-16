using MediatR;
using Reward.Application.Authorization;

namespace Reward.Application.Features.InventoryUseCase.GetHeroInventory;

public sealed record GetHeroInventoryQuery(Guid HeroId)
    : IRequest<HeroInventory?>,
        IHeroOwnedRequest;
