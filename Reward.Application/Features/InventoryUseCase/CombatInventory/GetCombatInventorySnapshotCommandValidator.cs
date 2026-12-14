using FluentValidation;

namespace Reward.Application.Features.InventoryUseCase.CombatInventory;

public sealed class GetCombatInventorySnapshotCommandValidator
    : AbstractValidator<GetCombatInventorySnapshotCommand>
{
    public GetCombatInventorySnapshotCommandValidator()
    {
        RuleFor(command => command.HeroId).NotEmpty();
        RuleFor(command => command.RunId).NotEmpty();
    }
}
