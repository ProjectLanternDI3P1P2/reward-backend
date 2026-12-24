using FluentValidation;

namespace Reward.Application.Features.InventoryUseCase.ConsumeConsumable;

public sealed class ConsumeConsumableCommandValidator : AbstractValidator<ConsumeConsumableCommand>
{
    public ConsumeConsumableCommandValidator()
    {
        When(
            command =>
                command.UseId.HasValue || command.PlayerId.HasValue || command.RunId.HasValue,
            () =>
            {
                RuleFor(command => command.UseId).NotNull().NotEqual(Guid.Empty);
                RuleFor(command => command.PlayerId).NotNull().NotEqual(Guid.Empty);
                RuleFor(command => command.RunId).NotNull().NotEqual(Guid.Empty);
            }
        );
        RuleFor(command => command.HeroId).NotEmpty();
        RuleFor(command => command.ItemInstanceId).NotEmpty();
        RuleFor(command => command.IdempotencyKey).NotEmpty().MaximumLength(200);
    }
}
