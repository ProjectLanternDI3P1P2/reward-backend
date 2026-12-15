using FluentValidation;

namespace Reward.Application.Features.InventoryUseCase.CaptureCombatInventorySnapshot;

public sealed class CaptureCombatInventorySnapshotCommandValidator
    : AbstractValidator<CaptureCombatInventorySnapshotCommand>
{
    public CaptureCombatInventorySnapshotCommandValidator()
    {
        RuleFor(command => command.HeroId).NotEmpty();
        RuleFor(command => command.RunId).NotEmpty();
    }
}
