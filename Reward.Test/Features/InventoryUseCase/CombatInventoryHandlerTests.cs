using FluentAssertions;
using Moq;
using Reward.Application.Features.InventoryUseCase.CombatInventory;
using Reward.Domain.Entities;
using Reward.Domain.Exceptions;
using Reward.Domain.Repositories;
using Reward.Domain.Services;

namespace Reward.Test.Features.InventoryUseCase;

public sealed class CombatInventoryHandlerTests
{
    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public void Validators_RequireScopeAndBoundedIdempotencyKey()
    {
        new GetCombatInventorySnapshotCommandValidator()
            .Validate(new GetCombatInventorySnapshotCommand(Guid.Empty, Guid.Empty))
            .Errors.Select(error => error.PropertyName)
            .Should()
            .BeEquivalentTo(["HeroId", "RunId"]);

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
    public async Task GetSnapshot_UsesRunSlotsAndFiltersUnknownModifiersAndUnavailableConsumables()
    {
        Guid heroId = Guid.NewGuid();
        Guid runId = Guid.NewGuid();
        var weapon = NewRunItem("TWO_HANDED_SWORD", baseDamage: 42, modifierStat: "ATTACK");
        var armor = NewRunItem("ARMOR", modifierStat: "DEFENSE");
        var unknown = NewRunItem("RING", modifierStat: "LUCK");
        var potion = NewRunItem("POTION");
        var reserved = NewRunItem("VIAL");
        reserved.State = "RESERVED";
        var session = new RunInventorySession
        {
            Status = "ACTIVE",
            ItemStates = [weapon, armor, unknown, potion, reserved],
            EquipmentStates =
            [
                Equip(weapon, "RIGHT_HAND"),
                Equip(weapon, "LEFT_HAND"),
                Equip(armor, "BODY"),
                Equip(unknown, "JEWELRY_1"),
            ],
        };
        var repository = RepositoryWithSession(heroId, runId, session);
        var handler = new GetCombatInventorySnapshotCommandHandler(
            repository.Object,
            Mock.Of<IClock>()
        );

        CombatInventoryView snapshot = await handler.Handle(
            new GetCombatInventorySnapshotCommand(heroId, runId),
            CancellationToken
        );

        snapshot.ActiveWeapon!.BaseDamage.Should().Be(42);
        snapshot.ActiveWeapon.Modifiers.Should().ContainSingle();
        snapshot.EquipmentModifiers.Should().ContainSingle().Which.RunItemId.Should().Be(armor.Id);
        snapshot.Consumables.Should().ContainSingle().Which.RunItemId.Should().Be(potion.Id);
        repository.Verify(repo => repo.AddSession(It.IsAny<RunInventorySession>()), Times.Never);
    }

    [Fact]
    public async Task Consume_WhenItemWasAcquiredInRun_PersistsUseWithoutPermanentInstance()
    {
        Guid heroId = Guid.NewGuid();
        Guid runId = Guid.NewGuid();
        var potion = NewRunItem("POTION");
        var session = new RunInventorySession
        {
            Id = Guid.NewGuid(),
            Status = "ACTIVE",
            ItemStates = [potion],
        };
        var repository = RepositoryWithSession(heroId, runId, session);
        var handler = new ConsumeCombatConsumableCommandHandler(
            repository.Object,
            Mock.Of<IClock>()
        );

        var command = new ConsumeCombatConsumableCommand(heroId, runId, potion.Id, "first");
        CombatConsumableConsumption result = await handler.Handle(command, CancellationToken);

        result.RemainingQuantity.Should().Be(0);
        potion.State.Should().Be("CONSUMED");
        repository.Verify(
            repo =>
                repo.AddUse(
                    It.Is<RunConsumableUse>(use =>
                        use.RunInventorySessionId == session.Id
                        && use.RunItemStateId == potion.Id
                        && use.IdempotencyKey == command.IdempotencyKey
                    )
                ),
            Times.Once
        );

        Func<Task> consumeAgain = () =>
            handler.Handle(command with { IdempotencyKey = "second" }, CancellationToken);
        await consumeAgain.Should().ThrowAsync<RunInventoryException>();
    }

    private static Mock<ICombatInventoryRepository> RepositoryWithSession(
        Guid heroId,
        Guid runId,
        RunInventorySession session
    )
    {
        Guid inventoryId = Guid.NewGuid();
        var repository = new Mock<ICombatInventoryRepository>();
        repository
            .Setup(repo => repo.LockInventoryAsync(heroId, CancellationToken))
            .ReturnsAsync(inventoryId);
        repository
            .Setup(repo => repo.GetSessionAsync(inventoryId, runId, CancellationToken))
            .ReturnsAsync(session);
        return repository;
    }

    private static RunItemState NewRunItem(
        string category,
        int baseDamage = 0,
        string? modifierStat = null
    )
    {
        var catalogueItem = new Item
        {
            Id = Guid.NewGuid(),
            BaseDamage = baseDamage,
            Category = new Category { Label = category },
        };
        if (modifierStat is not null)
        {
            catalogueItem.Modifiers.Add(
                new ItemModifier
                {
                    Modifier = new Modifier
                    {
                        Stat = modifierStat,
                        Type = "FLAT",
                        Value = 1,
                    },
                }
            );
        }

        return new RunItemState
        {
            Id = Guid.NewGuid(),
            Item = catalogueItem,
            ItemId = catalogueItem.Id,
            Quantity = 1,
            State = "AVAILABLE",
        };
    }

    private static RunEquipmentState Equip(RunItemState item, string slot) =>
        new()
        {
            RunItemState = item,
            Slot = new EquipmentSlot { Name = slot },
        };
}
