using FluentValidation;

namespace Reward.Application.Features.InventoryUseCase.ConsumeCombatConsumable;

public sealed class ConsumeCombatConsumableCommandValidator
    : AbstractValidator<ConsumeCombatConsumableCommand>
{
    public ConsumeCombatConsumableCommandValidator()
    {
        When(
            command =>
                command.UseId.HasValue
                || command.PlayerId.HasValue
                || command.ActionId.HasValue
                || command.CombatId.HasValue,
            () =>
            {
                RuleFor(command => command.UseId).NotNull().NotEqual(Guid.Empty);
                RuleFor(command => command.PlayerId).NotNull().NotEqual(Guid.Empty);
                RuleFor(command => command.CombatId).NotNull().NotEqual(Guid.Empty);
                RuleFor(command => command.ActionId).NotNull().Equal(command => command.UseId);
            }
        );
        RuleFor(command => command.HeroId).NotEmpty();
        RuleFor(command => command.RunId).NotEmpty();
        RuleFor(command => command.RunItemId).NotEmpty();
        RuleFor(command => command.IdempotencyKey).NotEmpty().MaximumLength(200);
    }
}
