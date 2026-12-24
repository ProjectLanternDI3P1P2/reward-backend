using Reward.Application.Abstractions;

namespace Reward.Application.Features.InventoryUseCase.RefillRunFlasks;

/// <summary>
/// Sent by Dungeon when a hero enters a run: its flasks come back, once per run. Returns false
/// when this run already refilled them.
/// </summary>
public sealed record RefillRunFlasksCommand(
    Guid HeroId,
    Guid RunId,
    string ClassCode,
    Guid? PlayerId = null
) : ICommand<bool>;
