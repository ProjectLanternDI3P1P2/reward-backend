using Reward.Application.Abstractions;
using Reward.Application.Features.RewardUseCase.GrantEnemyLoot;
using Reward.Contracts.Events.V1;
using Reward.Domain.Entities;

namespace Reward.Application.Features.RewardUseCase.RecordCombatXp;

public sealed record RecordCombatXpCommand(
    RewardedCombat Combat,
    int FighterCount,
    IReadOnlyList<GrantEnemyLootCommand>? Loot = null,
    bool IsSimulated = false
) : ICommand<CombatXpRoll?>;

public interface ICombatLootSettlement
{
    Task GrantAsync(IReadOnlyList<GrantEnemyLootCommand> enemies, CancellationToken token);
}
