using FluentValidation;

namespace Reward.Application.Features.RewardUseCase.SettleEnemyLoot;

public sealed class ConfirmEnemyLootCommandValidator : AbstractValidator<ConfirmEnemyLootCommand>
{
    public ConfirmEnemyLootCommandValidator()
    {
        RuleFor(command => command.RunId).NotEmpty();
        RuleFor(command => command.EnemyIds).NotEmpty();
        RuleForEach(command => command.EnemyIds).NotEmpty();
    }
}

public sealed class ReleaseEnemyLootCommandValidator : AbstractValidator<ReleaseEnemyLootCommand>
{
    public ReleaseEnemyLootCommandValidator()
    {
        RuleFor(command => command.RunId).NotEmpty();
        RuleFor(command => command.EnemyIds).NotEmpty();
        RuleForEach(command => command.EnemyIds).NotEmpty();
    }
}
