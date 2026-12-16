using Reward.Application.Abstractions;

namespace Reward.Application.Features.RewardUseCase.SettleEnemyLoot;

/// <summary>
/// Confirms the loot reserved for the defeated enemies of a combat, once Dungeon accepted
/// its result: the pending rewards are applied and their items become usable. Idempotent.
/// </summary>
public sealed record ConfirmEnemyLootCommand(Guid RunId, IReadOnlyList<Guid> EnemyIds)
    : ICommand<SettleEnemyLootResult>;

/// <summary>
/// Compensates the loot reserved for the defeated enemies of a combat, when Dungeon refused
/// its result for good: the pending rewards are released and their items removed. Idempotent.
/// </summary>
public sealed record ReleaseEnemyLootCommand(Guid RunId, IReadOnlyList<Guid> EnemyIds)
    : ICommand<SettleEnemyLootResult>;

/// <param name="SettledRewardCount">Rewards this call confirmed or released.</param>
/// <param name="AlreadySettledRewardCount">Rewards an earlier call had already settled the same way.</param>
public sealed record SettleEnemyLootResult(int SettledRewardCount, int AlreadySettledRewardCount);
