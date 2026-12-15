using FluentValidation;

namespace Reward.Application.Features.InventoryUseCase.ConsumeCombatConsumable;

public sealed class ConsumeCombatConsumableCommandValidator
    : AbstractValidator<ConsumeCombatConsumableCommand>
{
    public ConsumeCombatConsumableCommandValidator()
    {
        RuleFor(command => command.HeroId).NotEmpty();
        RuleFor(command => command.RunId).NotEmpty();
        RuleFor(command => command.RunItemId).NotEmpty();
        RuleFor(command => command.IdempotencyKey).NotEmpty().MaximumLength(200);
    }
}
