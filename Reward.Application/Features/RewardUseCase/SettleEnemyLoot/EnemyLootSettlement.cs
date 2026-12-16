using Reward.Domain.Repositories;
using RewardEntity = Reward.Domain.Entities.Reward;

namespace Reward.Application.Features.RewardUseCase.SettleEnemyLoot;

internal static class EnemyLootSettlement
{
    /// <summary>
    /// Serializes the settlements of the same enemies, always locked in the same order, then
    /// loads their rewards. A confirmation and a release of the same loot can never both win.
    /// </summary>
    public static async Task<IReadOnlyList<RewardEntity>> LockAndLoadAsync(
        IRewardRepository rewardRepository,
        Guid runId,
        IReadOnlyList<Guid> enemyIds,
        CancellationToken cancellationToken
    )
    {
        List<Guid> distinctEnemyIds = enemyIds.Distinct().Order().ToList();
        foreach (Guid enemyId in distinctEnemyIds)
        {
            await rewardRepository.LockKeyAsync(CreateLockKey(enemyId), cancellationToken);
        }

        return await rewardRepository.GetByRunAndCausesAsync(
            runId,
            distinctEnemyIds,
            cancellationToken
        );
    }

    private static string CreateLockKey(Guid enemyId) => $"ENEMY_LOOT_SETTLEMENT:{enemyId}";
}
