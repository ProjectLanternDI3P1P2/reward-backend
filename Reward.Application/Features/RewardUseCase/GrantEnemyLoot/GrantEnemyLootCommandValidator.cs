using FluentValidation;
using Reward.Domain.Enums;

namespace Reward.Application.Features.RewardUseCase.GrantEnemyLoot;

public sealed class GrantEnemyLootCommandValidator : AbstractValidator<GrantEnemyLootCommand>
{
    public GrantEnemyLootCommandValidator()
    {
        RuleFor(command => command.RunId).NotEmpty();
        RuleFor(command => command.EnemyId).NotEmpty();
        RuleFor(command => command.EnemyType)
            .Must(enemyType => enemyType is RewardSourceType.Monster or RewardSourceType.Boss)
            .WithMessage("An enemy must be a monster or a boss.");
        RuleFor(command => command.LootTableId).NotEmpty();
        RuleFor(command => command.Outcome).IsInEnum();
        RuleFor(command => command.Participants).NotEmpty();
        RuleForEach(command => command.Participants)
            .ChildRules(participant =>
            {
                participant.RuleFor(value => value.HeroId).NotEmpty();
                participant.RuleFor(value => value.Status).IsInEnum();
            });
        // A reservation comes from Combat, which only knows heroes: the player is optional.
        RuleForEach(command => command.Participants)
            .Must(participant => participant.PlayerId != Guid.Empty)
            .When(command => !command.Reserve)
            .WithMessage("A participant must have a player id.");
        RuleFor(command => command.Participants)
            .Must(participants =>
            {
                List<Guid> knownPlayerIds = participants
                    .Select(participant => participant.PlayerId)
                    .Where(playerId => playerId != Guid.Empty)
                    .ToList();
                return knownPlayerIds.Distinct().Count() == knownPlayerIds.Count;
            })
            .When(command => command.Participants is not null)
            .WithMessage("A player cannot be registered more than once.");
        RuleFor(command => command.Participants)
            .Must(participants =>
                participants.Select(participant => participant.HeroId).Distinct().Count()
                == participants.Count
            )
            .When(command => command.Participants is not null)
            .WithMessage("A hero cannot be registered more than once.");
    }
}
