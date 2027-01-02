using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Reward.Application.Features.InventoryUseCase.CaptureCombatInventorySnapshot;
using Reward.Domain.Entities;
using Reward.Domain.Enums;
using Reward.Domain.Exceptions;
using Reward.Domain.Repositories;
using Reward.Domain.Services;

namespace Reward.Test.Features.InventoryUseCase;

public sealed class CaptureCombatInventorySnapshotCommandHandlerTests
{
    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public void Validate_WhenIdentifiersAreEmpty_RejectsBothIdentifiers()
    {
        new CaptureCombatInventorySnapshotCommandValidator()
            .Validate(new CaptureCombatInventorySnapshotCommand(Guid.Empty, Guid.Empty))
            .Errors.Select(error => error.PropertyName)
            .Should()
            .BeEquivalentTo(["HeroId", "RunId"]);
    }

    [Fact]
    public async Task Handle_WithExistingSession_ReturnsUsableItemsAndKnownModifiers()
    {
        var request = new CaptureCombatInventorySnapshotCommand(Guid.NewGuid(), Guid.NewGuid());
        var weapon = NewRunItem(
            ItemCategory.TwoHandedSword,
            "Sword",
            baseDamage: 42,
            modifierStat: "ATTACK"
        );
        weapon.Item.CatalogueCode = "boss-hollowwatch";
        var armor = NewRunItem(ItemCategory.Armor, "Armor", modifierStat: "DEFENSE");
        var unknown = NewRunItem(ItemCategory.Ring, "Ring", modifierStat: "LUCK");
        var potion = NewRunItem(ItemCategory.Potion, "Potion");
        var vial = NewRunItem(ItemCategory.Vial, "Antifreeze vial");
        var reserved = NewRunItem(ItemCategory.Vial, "Reserved vial");
        reserved.State = ItemInstanceStatus.Reserved.ToCode();
        Guid sessionId = Guid.NewGuid();
        RunItemState[] items = [weapon, armor, unknown, potion, reserved, vial];
        foreach (RunItemState item in items)
        {
            item.RunInventorySessionId = sessionId;
        }

        var session = new RunInventorySession
        {
            Id = sessionId,
            Status = RunInventorySessionStatus.Active,
            ItemStates = items,
            EquipmentStates =
            [
                Equip(weapon, EquipmentSlotName.RightHand),
                Equip(weapon, EquipmentSlotName.LeftHand),
                Equip(armor, EquipmentSlotName.Body),
                Equip(unknown, EquipmentSlotName.Jewelry1),
            ],
        };
        var repository = CreateRepository(request, out Guid inventoryId);
        repository
            .Setup(repo => repo.GetSessionAsync(inventoryId, request.RunId, CancellationToken))
            .ReturnsAsync(session);
        repository
            .Setup(repo => repo.LoadInventoryAsync(inventoryId, CancellationToken))
            .ReturnsAsync(BagOf(session, request.HeroId));
        var clock = new Mock<IClock>();
        clock.SetupGet(candidate => candidate.UtcNow).Returns(DateTimeOffset.UnixEpoch);
        var handler = new CaptureCombatInventorySnapshotCommandHandler(
            repository.Object,
            clock.Object,
            NullLogger<CaptureCombatInventorySnapshotCommandHandler>.Instance
        );

        CombatInventoryView snapshot = await handler.Handle(request, CancellationToken);

        snapshot
            .Powers.Should()
            .ContainSingle()
            .Which.CatalogueCode.Should()
            .Be("boss-hollowwatch");
        snapshot.CapturedAt.Should().Be(DateTimeOffset.UnixEpoch);
        snapshot.ActiveWeapon!.BaseDamage.Should().Be(42);
        snapshot.ActiveWeapon.RunItemId.Should().Be(weapon.Id);
        snapshot.ActiveWeapon.Modifiers.Should().ContainSingle();
        snapshot.EquipmentModifiers.Should().ContainSingle().Which.RunItemId.Should().Be(armor.Id);
        snapshot
            .EquipmentLook.Should()
            .BeEquivalentTo(
                new[]
                {
                    new CombatEquippedItemView("TWO_HANDED_SWORD", "Sword", "RARE"),
                    new CombatEquippedItemView("ARMOR", "Armor", "RARE"),
                    new CombatEquippedItemView("RING", "Ring", "RARE"),
                }
            );
        snapshot.Consumables.Select(item => item.RunItemId).Should().Equal(vial.Id, potion.Id);
        clock.VerifyGet(candidate => candidate.UtcNow, Times.Once);
        repository.Verify(repo => repo.AddSession(It.IsAny<RunInventorySession>()), Times.Never);
    }

    [Fact]
    public async Task Handle_WithSnapshotWithoutSession_RejectsRebuildingFromPermanentInventory()
    {
        var request = new CaptureCombatInventorySnapshotCommand(Guid.NewGuid(), Guid.NewGuid());
        var repository = CreateRepository(request, out Guid inventoryId);
        repository
            .Setup(repo => repo.SnapshotExistsAsync(inventoryId, request.RunId, CancellationToken))
            .ReturnsAsync(true);
        var handler = new CaptureCombatInventorySnapshotCommandHandler(
            repository.Object,
            Mock.Of<IClock>(),
            NullLogger<CaptureCombatInventorySnapshotCommandHandler>.Instance
        );

        Func<Task> capture = () => handler.Handle(request, CancellationToken);

        await capture.Should().ThrowAsync<RunInventorySnapshotWithoutSessionException>();
        repository.Verify(
            repo => repo.LoadInventoryAsync(inventoryId, CancellationToken),
            Times.Never
        );
        repository.Verify(repo => repo.AddSession(It.IsAny<RunInventorySession>()), Times.Never);
    }

    [Fact]
    public async Task Handle_HeroWithoutBag_GivesItAnEmptyOneAndCapturesIt()
    {
        var request = new CaptureCombatInventorySnapshotCommand(Guid.NewGuid(), Guid.NewGuid());
        Inventory? created = null;
        var repository = new Mock<ICombatInventoryRepository>();
        repository
            .Setup(repo => repo.CreateInventoryAsync(It.IsAny<Inventory>(), CancellationToken))
            .Callback((Inventory inventory, CancellationToken _) => created = inventory)
            .ReturnsAsync((Inventory inventory, CancellationToken _) => inventory.Id);
        repository
            .Setup(repo => repo.LoadInventoryAsync(It.IsAny<Guid>(), CancellationToken))
            .ReturnsAsync(() => created!);
        var handler = new CaptureCombatInventorySnapshotCommandHandler(
            repository.Object,
            Mock.Of<IClock>(clock => clock.UtcNow == DateTimeOffset.UnixEpoch),
            NullLogger<CaptureCombatInventorySnapshotCommandHandler>.Instance
        );

        CombatInventoryView snapshot = await handler.Handle(request, CancellationToken);

        created!.HeroId.Should().Be(request.HeroId);
        created.ItemCapacity.Should().Be(Inventory.MaximumItemSlots);
        created.PotionCapacity.Should().Be(Inventory.MaximumPotionSlots);
        snapshot.ActiveWeapon.Should().BeNull();
        snapshot.Consumables.Should().BeEmpty();
        repository.Verify(
            repo =>
                repo.AddSession(
                    It.Is<RunInventorySession>(session =>
                        session.InventorySnapshot.InventoryId == created.Id
                    )
                ),
            Times.Once
        );
    }

    private static Mock<ICombatInventoryRepository> CreateRepository(
        CaptureCombatInventorySnapshotCommand request,
        out Guid inventoryId
    )
    {
        inventoryId = Guid.NewGuid();
        var repository = new Mock<ICombatInventoryRepository>();
        repository
            .Setup(repo => repo.LockInventoryAsync(request.HeroId, CancellationToken))
            .ReturnsAsync(inventoryId);
        return repository;
    }

    private static RunItemState NewRunItem(
        ItemCategory category,
        string name,
        int baseDamage = 0,
        string? modifierStat = null
    )
    {
        var catalogueItem = new Item
        {
            Id = Guid.NewGuid(),
            Name = name,
            BaseDamage = baseDamage,
            Category = new Category { Label = category.ToCode() },
            Rarity = new Rarity { Label = "RARE" },
        };
        if (modifierStat is not null)
        {
            catalogueItem.Modifiers.Add(
                new ItemModifier
                {
                    Modifier = new Modifier
                    {
                        Stat = modifierStat,
                        Type = CombatModifierType.Flat.ToCode(),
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
            ItemInstanceId = Guid.NewGuid(),
            Quantity = 1,
            State = ItemInstanceStatus.Available.ToCode(),
        };
    }

    private static RunEquipmentState Equip(RunItemState item, EquipmentSlotName slot) =>
        new()
        {
            RunInventorySessionId = item.RunInventorySessionId,
            RunItemStateId = item.Id,
            RunItemState = item,
            Slot = new EquipmentSlot { Name = slot.ToCode() },
        };

    /// <summary>The bag the session was copied from, unchanged since.</summary>
    private static Inventory BagOf(RunInventorySession session, Guid heroId) =>
        new()
        {
            HeroId = heroId,
            ItemInstances = session
                .ItemStates.Select(item => new ItemInstance
                {
                    Id = item.ItemInstanceId!.Value,
                    Item = item.Item,
                    ItemId = item.ItemId,
                    Quantity = item.Quantity,
                    Status = Enum.Parse<ItemInstanceStatus>(item.State, ignoreCase: true),
                    Equipment = session
                        .EquipmentStates.Where(equipment => equipment.RunItemState == item)
                        .Select(equipment => new Equipment
                        {
                            HeroId = heroId,
                            Slot = equipment.Slot,
                            Quantity = 1,
                        })
                        .ToList(),
                })
                .ToList(),
        };
}
