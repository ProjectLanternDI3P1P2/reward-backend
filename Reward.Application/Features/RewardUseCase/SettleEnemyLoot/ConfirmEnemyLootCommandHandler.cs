using MediatR;
using Reward.Domain.Entities;
using Reward.Domain.Enums;
using Reward.Domain.Exceptions;
using Reward.Domain.Repositories;
using Reward.Domain.Services;
using ILogger = Serilog.ILogger;
using RewardEntity = Reward.Domain.Entities.Reward;

namespace Reward.Application.Features.RewardUseCase.SettleEnemyLoot;

public sealed class ConfirmEnemyLootCommandHandler(
    IRewardRepository rewardRepository,
    IClock clock,
    ILogger logger
) : IRequestHandler<ConfirmEnemyLootCommand, SettleEnemyLootResult>
{
    public async Task<SettleEnemyLootResult> Handle(
        ConfirmEnemyLootCommand request,
        CancellationToken cancellationToken
    )
    {
        IReadOnlyList<RewardEntity> rewards = await EnemyLootSettlement.LockAndLoadAsync(
            rewardRepository,
            request.RunId,
            request.EnemyIds,
            cancellationToken
        );

        DateTimeOffset now = clock.UtcNow;
        int settled = 0;
        int alreadySettled = 0;
        foreach (RewardEntity reward in rewards)
        {
            switch (reward.Status)
            {
                case RewardStatus.Applied:
                    alreadySettled++;
                    continue;
                case RewardStatus.Pending:
                    break;
                default:
                    throw new RewardConflictException(
                        reward.RewardKey,
                        $"is {reward.Status.ToCode()} and cannot be confirmed"
                    );
            }

            foreach (RewardItem item in reward.Items)
            {
                if (item.ItemInstance is { Status: ItemInstanceStatus.Reserved } itemInstance)
                {
                    itemInstance.Status = ItemInstanceStatus.Available;
                    itemInstance.UpdatedAt = now;
                }
            }

            reward.Status = RewardStatus.Applied;
            settled++;
        }

        logger.Information(
            "Enemy loot of run {RunId} confirmed for {EnemyCount} enemy(ies): {Settled} reward(s) applied, {AlreadySettled} already applied",
            request.RunId,
            request.EnemyIds.Count,
            settled,
            alreadySettled
        );

        return new SettleEnemyLootResult(settled, alreadySettled);
    }
}
