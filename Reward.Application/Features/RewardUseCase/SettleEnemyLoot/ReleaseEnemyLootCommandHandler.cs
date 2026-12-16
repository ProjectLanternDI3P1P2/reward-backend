using MediatR;
using Reward.Domain.Entities;
using Reward.Domain.Enums;
using Reward.Domain.Exceptions;
using Reward.Domain.Repositories;
using ILogger = Serilog.ILogger;
using RewardEntity = Reward.Domain.Entities.Reward;

namespace Reward.Application.Features.RewardUseCase.SettleEnemyLoot;

public sealed class ReleaseEnemyLootCommandHandler(
    IRewardRepository rewardRepository,
    IInventoryRepository inventoryRepository,
    ILogger logger
) : IRequestHandler<ReleaseEnemyLootCommand, SettleEnemyLootResult>
{
    public async Task<SettleEnemyLootResult> Handle(
        ReleaseEnemyLootCommand request,
        CancellationToken cancellationToken
    )
    {
        IReadOnlyList<RewardEntity> rewards = await EnemyLootSettlement.LockAndLoadAsync(
            rewardRepository,
            request.RunId,
            request.EnemyIds,
            cancellationToken
        );

        int settled = 0;
        int alreadySettled = 0;
        foreach (RewardEntity reward in rewards)
        {
            switch (reward.Status)
            {
                case RewardStatus.Released:
                    alreadySettled++;
                    continue;
                case RewardStatus.Pending:
                    break;
                default:
                    // A confirmed reward belongs to the hero: it is never taken back.
                    throw new RewardConflictException(
                        reward.RewardKey,
                        $"is {reward.Status.ToCode()} and cannot be released"
                    );
            }

            foreach (RewardItem item in reward.Items)
            {
                // Reserved items cannot be equipped, consumed, sold or removed, so they are
                // still exactly what the reservation credited.
                if (item.ItemInstance is { Status: ItemInstanceStatus.Reserved } itemInstance)
                {
                    inventoryRepository.RemoveItemInstance(itemInstance);
                    item.ItemInstanceId = null;
                    item.ItemInstance = null;
                }
            }

            reward.Status = RewardStatus.Released;
            settled++;
        }

        logger.Information(
            "Enemy loot of run {RunId} released for {EnemyCount} enemy(ies): {Settled} reward(s) released, {AlreadySettled} already released",
            request.RunId,
            request.EnemyIds.Count,
            settled,
            alreadySettled
        );

        return new SettleEnemyLootResult(settled, alreadySettled);
    }
}
