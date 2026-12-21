using FluentValidation;

namespace Reward.Application.Features.InventoryUseCase.RefillRunFlasks;

public sealed class RefillRunFlasksCommandValidator : AbstractValidator<RefillRunFlasksCommand>
{
    public RefillRunFlasksCommandValidator()
    {
        RuleFor(command => command.HeroId).NotEmpty();
        RuleFor(command => command.RunId).NotEmpty();
        RuleFor(command => command.ClassCode).NotEmpty().MaximumLength(50);
    }
}
