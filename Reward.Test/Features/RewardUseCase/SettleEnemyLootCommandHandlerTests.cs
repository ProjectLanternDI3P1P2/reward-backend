using FluentAssertions;
using Moq;
using Reward.Application.Features.RewardUseCase.SettleEnemyLoot;
using Reward.Domain.Entities;
using Reward.Domain.Enums;
using Reward.Domain.Exceptions;
using Reward.Domain.Repositories;
using Reward.Domain.Services;
using Serilog;
using RewardEntity = Reward.Domain.Entities.Reward;

namespace Reward.Test.Features.RewardUseCase;

public sealed class SettleEnemyLootCommandHandlerTests
{
    private readonly Guid runId = Guid.NewGuid();
    private readonly Guid enemyId = Guid.NewGuid();
    private readonly Mock<IRewardRepository> rewardRepository = new();
    private readonly Mock<IInventoryRepository> inventoryRepository = new();

    [Fact]
    public async Task Confirm_PendingReward_AppliesItAndMakesItsItemsUsable()
    {
        // Arrange
        RewardEntity reward = CreateReward(RewardStatus.Pending, ItemInstanceStatus.Reserved);
        SetupRewards(reward);

        // Act
        SettleEnemyLootResult result = await CreateConfirmHandler()
            .Handle(
                new ConfirmEnemyLootCommand(runId, [enemyId]),
                TestContext.Current.CancellationToken
            );

        // Assert
        result.Should().Be(new SettleEnemyLootResult(1, 0));
        reward.Status.Should().Be(RewardStatus.Applied);
        reward.Items.Single().ItemInstance!.Status.Should().Be(ItemInstanceStatus.Available);
    }

    [Fact]
    public async Task Confirm_AlreadyAppliedReward_IsIdempotent()
    {
        // Arrange
        RewardEntity reward = CreateReward(RewardStatus.Applied, ItemInstanceStatus.Equipped);
        SetupRewards(reward);

        // Act
        SettleEnemyLootResult result = await CreateConfirmHandler()
            .Handle(
                new ConfirmEnemyLootCommand(runId, [enemyId]),
                TestContext.Current.CancellationToken
            );

        // Assert
        result.Should().Be(new SettleEnemyLootResult(0, 1));
        reward.Items.Single().ItemInstance!.Status.Should().Be(ItemInstanceStatus.Equipped);
    }

    [Fact]
    public async Task Confirm_ReleasedReward_IsRefused()
    {
        // Arrange
        SetupRewards(CreateReward(RewardStatus.Released, itemStatus: null));

        // Act
        Func<Task> action = () =>
            CreateConfirmHandler()
                .Handle(
                    new ConfirmEnemyLootCommand(runId, [enemyId]),
                    TestContext.Current.CancellationToken
                );

        // Assert
        await action
            .Should()
            .ThrowAsync<RewardConflictException>()
            .WithMessage("*cannot be confirmed*");
    }

    [Fact]
    public async Task Release_PendingReward_RemovesItsItemsAndReleasesIt()
    {
        // Arrange
        RewardEntity reward = CreateReward(RewardStatus.Pending, ItemInstanceStatus.Reserved);
        ItemInstance reserved = reward.Items.Single().ItemInstance!;
        SetupRewards(reward);

        // Act
        SettleEnemyLootResult result = await CreateReleaseHandler()
            .Handle(
                new ReleaseEnemyLootCommand(runId, [enemyId]),
                TestContext.Current.CancellationToken
            );

        // Assert
        result.Should().Be(new SettleEnemyLootResult(1, 0));
        reward.Status.Should().Be(RewardStatus.Released);
        reward.Items.Single().ItemInstanceId.Should().BeNull();
        inventoryRepository.Verify(repository => repository.RemoveItemInstance(reserved), Times.Once);
    }

    [Fact]
    public async Task Release_AlreadyReleasedReward_IsIdempotent()
    {
        // Arrange
        SetupRewards(CreateReward(RewardStatus.Released, itemStatus: null));

        // Act
        SettleEnemyLootResult result = await CreateReleaseHandler()
            .Handle(
                new ReleaseEnemyLootCommand(runId, [enemyId]),
                TestContext.Current.CancellationToken
            );

        // Assert
        result.Should().Be(new SettleEnemyLootResult(0, 1));
        inventoryRepository.Verify(
            repository => repository.RemoveItemInstance(It.IsAny<ItemInstance>()),
            Times.Never
        );
    }

    [Fact]
    public async Task Release_EnemyWithoutReservedLoot_DoesNothing()
    {
        // Arrange
        SetupRewards();

        // Act
        SettleEnemyLootResult result = await CreateReleaseHandler()
            .Handle(
                new ReleaseEnemyLootCommand(runId, [enemyId]),
                TestContext.Current.CancellationToken
            );

        // Assert
        result.Should().Be(new SettleEnemyLootResult(0, 0));
    }

    [Fact]
    public async Task Release_ConfirmedReward_IsNeverTakenBack()
    {
        // Arrange
        SetupRewards(CreateReward(RewardStatus.Applied, ItemInstanceStatus.Available));

        // Act
        Func<Task> action = () =>
            CreateReleaseHandler()
                .Handle(
                    new ReleaseEnemyLootCommand(runId, [enemyId]),
                    TestContext.Current.CancellationToken
                );

        // Assert
        await action
            .Should()
            .ThrowAsync<RewardConflictException>()
            .WithMessage("*cannot be released*");
        inventoryRepository.Verify(
            repository => repository.RemoveItemInstance(It.IsAny<ItemInstance>()),
            Times.Never
        );
    }

    [Fact]
    public async Task Settlement_LocksEveryEnemyInAStableOrder()
    {
        // Arrange
        Guid first = new("00000000-0000-0000-0000-000000000001");
        Guid second = new("00000000-0000-0000-0000-000000000002");
        var lockedKeys = new List<string>();
        rewardRepository
            .Setup(repository =>
                repository.LockKeyAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())
            )
            .Callback<string, CancellationToken>((key, _) => lockedKeys.Add(key))
            .Returns(Task.CompletedTask);
        SetupRewards();

        // Act
        await CreateConfirmHandler()
            .Handle(
                new ConfirmEnemyLootCommand(runId, [second, first, second]),
                TestContext.Current.CancellationToken
            );

        // Assert
        lockedKeys
            .Should()
            .Equal($"ENEMY_LOOT_SETTLEMENT:{first}", $"ENEMY_LOOT_SETTLEMENT:{second}");
    }

    [Fact]
    public void Validate_EmptySettlement_IsInvalid()
    {
        // Act
        var confirm = new ConfirmEnemyLootCommandValidator().Validate(
            new ConfirmEnemyLootCommand(Guid.Empty, [])
        );
        var release = new ReleaseEnemyLootCommandValidator().Validate(
            new ReleaseEnemyLootCommand(runId, [Guid.Empty])
        );

        // Assert
        confirm.IsValid.Should().BeFalse();
        release.IsValid.Should().BeFalse();
    }

    private void SetupRewards(params RewardEntity[] rewards) =>
        rewardRepository
            .Setup(repository =>
                repository.GetByRunAndCausesAsync(
                    runId,
                    It.IsAny<IReadOnlyCollection<Guid>>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(rewards);

    private RewardEntity CreateReward(RewardStatus status, ItemInstanceStatus? itemStatus)
    {
        Guid heroId = Guid.NewGuid();
        var reward = new RewardEntity
        {
            Id = Guid.NewGuid(),
            HeroId = heroId,
            RunId = runId,
            CauseId = enemyId,
            Status = status,
            RewardKey = RewardEntity.CreateKey(RewardSourceType.Monster, enemyId, heroId),
        };
        ItemInstance? itemInstance = itemStatus is null
            ? null
            : new ItemInstance
            {
                Id = Guid.NewGuid(),
                ItemId = Guid.NewGuid(),
                Status = itemStatus.Value,
                Quantity = 1,
            };
        reward.Items.Add(
            new RewardItem
            {
                Id = Guid.NewGuid(),
                RewardId = reward.Id,
                ItemId = itemInstance?.ItemId ?? Guid.NewGuid(),
                ItemInstanceId = itemInstance?.Id,
                ItemInstance = itemInstance,
                Quantity = 1,
            }
        );
        return reward;
    }

    private ConfirmEnemyLootCommandHandler CreateConfirmHandler() =>
        new(rewardRepository.Object, new FixedClock(), new LoggerConfiguration().CreateLogger());

    private ReleaseEnemyLootCommandHandler CreateReleaseHandler() =>
        new(
            rewardRepository.Object,
            inventoryRepository.Object,
            new LoggerConfiguration().CreateLogger()
        );

    private sealed class FixedClock : IClock
    {
        public DateTimeOffset UtcNow => new(2026, 12, 16, 12, 0, 0, TimeSpan.Zero);
    }
}
