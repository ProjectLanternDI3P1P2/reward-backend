using Reward.Application.Abstractions;
using Reward.Application.Authorization;

namespace Reward.Application.Features.InventoryUseCase.EquipItem;

public sealed record EquipItemCommand(Guid HeroId, Guid ItemInstanceId, Guid SlotId)
    : ICommand,
        IHeroOwnedRequest;
