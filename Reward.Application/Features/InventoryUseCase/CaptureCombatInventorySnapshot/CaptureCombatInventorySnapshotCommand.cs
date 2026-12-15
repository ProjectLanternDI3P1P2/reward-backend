using Reward.Application.Abstractions;

namespace Reward.Application.Features.InventoryUseCase.CaptureCombatInventorySnapshot;

public sealed record CaptureCombatInventorySnapshotCommand(Guid HeroId, Guid RunId)
    : ICommand<CombatInventoryView>;
