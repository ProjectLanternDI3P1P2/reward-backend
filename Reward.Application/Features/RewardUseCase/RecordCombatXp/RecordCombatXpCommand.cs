using Reward.Application.Abstractions;
using Reward.Contracts.Events.V1;
using Reward.Domain.Entities;

namespace Reward.Application.Features.RewardUseCase.RecordCombatXp;

public sealed record RecordCombatXpCommand(RewardedCombat Combat, int FighterCount)
    : ICommand<CombatXpRoll?>;
