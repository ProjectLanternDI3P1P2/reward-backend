using FluentAssertions;
using Moq;
using Reward.Application.Features.InventoryUseCase.ConsumeCombatConsumable;
using Reward.Application.Messaging;
using Reward.Domain.Entities;
using Reward.Domain.Enums;
using Reward.Domain.Exceptions;
using Reward.Domain.Repositories;
using Reward.Domain.Services;

namespace Reward.Test.Features.InventoryUseCase;

public sealed class ConsumeCombatConsumableCommandHandlerTests
{
    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public void Validate_WhenIdentifiersAreEmptyAndKeyTooLong_RejectsAllFields()
    {
        new ConsumeCombatConsumableCommandValidator()
            .Validate(
                new ConsumeCombatConsumableCommand(
                    Guid.Empty,
                    Guid.Empty,
                    Guid.Empty,
                    new string('x', 201)
                )
            )
            .Errors.Select(error => error.PropertyName)
            .Should()
            .BeEquivalentTo(["HeroId", "RunId", "RunItemId", "IdempotencyKey"]);
    }

    [Fact]
    public async Task Handle_LastUnit_TakesItFromTheRunAndRemovesTheBagInstance()
    {
        ItemInstance instance = NewPotionInstance();
        RunItemState potion = RunItemOf(instance);
        var request = new ConsumeCombatConsumableCommand(
            Guid.NewGuid(),
            Guid.NewGuid(),
            potion.Id,
            "first"
        );
        var session = new RunInventorySession
        {
            Id = Guid.NewGuid(),
            Status = RunInventorySessionStatus.Active,
            ItemStates = [potion],
        };
        var repository = RepositoryWithSession(request, session);
        var inventoryRepository = RepositoryWithBag(request.HeroId, instance);
        var handler = new ConsumeCombatConsumableCommandHandler(
            repository.Object,
            inventoryRepository.Object,
            Mock.Of<IClock>()
        );

        ConsumeCombatConsumableResult result = await handler.Handle(request, CancellationToken);

        result.RemainingQuantity.Should().Be(0);
        result.AlreadyConsumed.Should().BeFalse();
        potion.State.Should().Be(ItemInstanceStatus.Consumed.ToCode());
        repository.Verify(
            repo =>
                repo.AddUse(
                    It.Is<RunConsumableUse>(use =>
                        use.RunInventorySessionId == session.Id
                        && use.RunItemStateId == potion.Id
                        && use.IdempotencyKey == request.IdempotencyKey
                    )
                ),
            Times.Once
        );
        inventoryRepository.Verify(repo => repo.RemoveItemInstance(instance), Times.Once);
        inventoryRepository.Verify(
            repo =>
                repo.AddOutboxMessage(
                    It.Is<OutboxMessage>(message =>
                        message.Type == InventoryOutboxMessages.ItemConsumedEventType
                        && message.CausationId == request.IdempotencyKey
                    )
                ),
            Times.Once
        );

        Func<Task> consumeAgain = () =>
            handler.Handle(request with { IdempotencyKey = "second" }, CancellationToken);
        await consumeAgain.Should().ThrowAsync<ItemNotConsumableException>();
    }

    [Fact]
    public async Task Handle_InstanceReservedSinceTheFightStarted_RefusesTheUse()
    {
        ItemInstance instance = NewPotionInstance();
        RunItemState potion = RunItemOf(instance);
        instance.Status = ItemInstanceStatus.Reserved;

        await AssertRefusedAsync<ItemUnavailableException>(potion, instance);

        instance.Quantity.Should().Be(1);
    }

    [Fact]
    public async Task Handle_InstanceGoneSinceTheFightStarted_RefusesTheUse() =>
        await AssertRefusedAsync<KeyNotFoundException>(RunItemOf(NewPotionInstance()));

    private static async Task AssertRefusedAsync<TException>(
        RunItemState potion,
        params ItemInstance[] bag
    )
        where TException : Exception
    {
        var request = new ConsumeCombatConsumableCommand(
            Guid.NewGuid(),
            Guid.NewGuid(),
            potion.Id,
            "refused"
        );
        var repository = RepositoryWithSession(
            request,
            new RunInventorySession
            {
                Id = Guid.NewGuid(),
                Status = RunInventorySessionStatus.Active,
                ItemStates = [potion],
            }
        );
        var inventoryRepository = RepositoryWithBag(request.HeroId, bag);
        var handler = new ConsumeCombatConsumableCommandHandler(
            repository.Object,
            inventoryRepository.Object,
            Mock.Of<IClock>()
        );

        Func<Task> consume = () => handler.Handle(request, CancellationToken);

        await consume.Should().ThrowAsync<TException>();
        repository.Verify(repo => repo.AddUse(It.IsAny<RunConsumableUse>()), Times.Never);
        inventoryRepository.Verify(
            repo => repo.RemoveItemInstance(It.IsAny<ItemInstance>()),
            Times.Never
        );
        inventoryRepository.Verify(
            repo => repo.AddOutboxMessage(It.IsAny<OutboxMessage>()),
            Times.Never
        );
    }

    [Fact]
    public async Task Handle_WithExistingUseAfterClosure_ReturnsRecordedQuantityAndReplayFlag()
    {
        var request = new ConsumeCombatConsumableCommand(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            "retry"
        );
        var session = new RunInventorySession
        {
            Id = Guid.NewGuid(),
            Status = RunInventorySessionStatus.Active,
            ClosedAt = DateTimeOffset.UnixEpoch,
        };
        var repository = RepositoryWithSession(request, session);
        repository
            .Setup(repo => repo.LockAndGetUseAsync(request.IdempotencyKey, CancellationToken))
            .ReturnsAsync(
                new RunConsumableUse
                {
                    RunInventorySessionId = session.Id,
                    RunItemStateId = request.RunItemId,
                    RemainingQuantity = 4,
                }
            );
        var handler = new ConsumeCombatConsumableCommandHandler(
            repository.Object,
            Mock.Of<IInventoryRepository>(),
            Mock.Of<IClock>()
        );

        ConsumeCombatConsumableResult result = await handler.Handle(request, CancellationToken);

        result
            .Should()
            .Be(new ConsumeCombatConsumableResult(request.RunItemId, 4, AlreadyConsumed: true));
        repository.Verify(repo => repo.AddUse(It.IsAny<RunConsumableUse>()), Times.Never);
    }

    [Fact]
    public async Task Handle_WithNewKeyAfterClosure_RejectsConsumption()
    {
        var request = new ConsumeCombatConsumableCommand(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            "new-key"
        );
        var potion = new RunItemState
        {
            Id = request.RunItemId,
            Item = new Item { Category = new Category { Label = ItemCategory.Potion.ToCode() } },
            Quantity = 2,
            State = ItemInstanceStatus.Available.ToCode(),
        };
        var session = new RunInventorySession
        {
            Id = Guid.NewGuid(),
            Status = RunInventorySessionStatus.Active,
            ClosedAt = DateTimeOffset.UnixEpoch,
            ItemStates = [potion],
        };
        potion.RunInventorySessionId = session.Id;
        var repository = RepositoryWithSession(request, session);
        var handler = new ConsumeCombatConsumableCommandHandler(
            repository.Object,
            Mock.Of<IInventoryRepository>(),
            Mock.Of<IClock>()
        );

        Func<Task> consume = () => handler.Handle(request, CancellationToken);

        await consume.Should().ThrowAsync<RunInventorySessionNotActiveException>();
        potion.Quantity.Should().Be(2);
        repository.Verify(repo => repo.AddUse(It.IsAny<RunConsumableUse>()), Times.Never);
    }

    [Fact]
    public async Task Handle_WithMissingRunItem_RejectsConsumption()
    {
        var request = new ConsumeCombatConsumableCommand(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            "new-key"
        );
        var session = new RunInventorySession
        {
            Id = Guid.NewGuid(),
            Status = RunInventorySessionStatus.Active,
        };
        var repository = RepositoryWithSession(request, session);
        var handler = new ConsumeCombatConsumableCommandHandler(
            repository.Object,
            Mock.Of<IInventoryRepository>(),
            Mock.Of<IClock>()
        );

        Func<Task> consume = () => handler.Handle(request, CancellationToken);

        await consume.Should().ThrowAsync<RunItemNotInSessionException>();
        repository.Verify(repo => repo.AddUse(It.IsAny<RunConsumableUse>()), Times.Never);
    }

    private static Mock<ICombatInventoryRepository> RepositoryWithSession(
        ConsumeCombatConsumableCommand request,
        RunInventorySession session
    )
    {
        Guid inventoryId = Guid.NewGuid();
        var repository = new Mock<ICombatInventoryRepository>();
        repository
            .Setup(repo => repo.LockInventoryAsync(request.HeroId, CancellationToken))
            .ReturnsAsync(inventoryId);
        repository
            .Setup(repo => repo.GetSessionAsync(inventoryId, request.RunId, CancellationToken))
            .ReturnsAsync(session);
        return repository;
    }

    private static Mock<IInventoryRepository> RepositoryWithBag(
        Guid heroId,
        params ItemInstance[] bag
    )
    {
        var repository = new Mock<IInventoryRepository>();
        repository
            .Setup(repo => repo.GetByHeroIdForUpdateAsync(heroId, CancellationToken))
            .ReturnsAsync(new Inventory { HeroId = heroId, ItemInstances = bag.ToList() });
        return repository;
    }

    private static ItemInstance NewPotionInstance() =>
        new()
        {
            Id = Guid.NewGuid(),
            Item = new Item { Category = new Category { Label = ItemCategory.Potion.ToCode() } },
            Quantity = 1,
            Status = ItemInstanceStatus.Available,
        };

    private static RunItemState RunItemOf(ItemInstance instance) =>
        new()
        {
            Id = Guid.NewGuid(),
            Item = instance.Item,
            ItemInstanceId = instance.Id,
            Quantity = instance.Quantity,
            State = instance.Status.ToCode(),
        };
}
