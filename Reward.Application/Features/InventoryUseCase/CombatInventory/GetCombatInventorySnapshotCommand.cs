using Reward.Application.Abstractions;

namespace Reward.Application.Features.InventoryUseCase.CombatInventory;

// The first snapshot creates persistent run state, so this is transactional.
public sealed record GetCombatInventorySnapshotCommand(Guid HeroId, Guid RunId)
    : ICommand<CombatInventoryView>;
