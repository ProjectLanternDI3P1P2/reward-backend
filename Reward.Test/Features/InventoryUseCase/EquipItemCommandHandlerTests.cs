using FluentAssertions;
using Moq;
using Reward.Application.Authorization;
using Reward.Application.Features.InventoryUseCase.EquipItem;
using Reward.Application.Ports;
using Reward.Domain.Entities;
using Reward.Domain.Enums;
using Reward.Domain.Exceptions;
using Reward.Domain.Repositories;
using Reward.Domain.Services;

namespace Reward.Test.Features.InventoryUseCase;

public sealed class EquipItemCommandHandlerTests
{
    private static readonly Guid WarriorHeroId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly DateTimeOffset Now = new(2026, 9, 28, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Handle_EligibleSword_ReplacesRightHandEquipmentAndMarksItEquipped()
    {
        EquipmentSlot rightHand = CreateSlot("RIGHT_HAND");
        ItemInstance sword = CreateItemInstance("SWORD");
        ItemInstance oldSword = CreateItemInstance(
            "SWORD",
            status: ItemInstanceStatus.Equipped,
            equipment: [CreateEquipment(rightHand.Id)]
        );
        var repository = CreateRepository(sword, oldSword);
        SetupSlots(repository, rightHand);
        var handler = CreateHandler(repository);

        await handler.Handle(
            new EquipItemCommand(WarriorHeroId, sword.Id, rightHand.Id),
            TestContext.Current.CancellationToken
        );

        sword.Status.Should().Be(ItemInstanceStatus.Equipped);
        oldSword.Status.Should().Be(ItemInstanceStatus.Available);
        repository.Verify(
            repository => repository.RemoveEquipment(oldSword.Equipment.Single()),
            Times.Once
        );
        repository.Verify(
            repository =>
                repository.AddEquipment(
                    It.Is<Equipment>(equipment =>
                        equipment.ItemInstanceId == sword.Id && equipment.SlotId == rightHand.Id
                    )
                ),
            Times.Once
        );
    }

    [Theory]
    [InlineData("trail-shortbow-1")]
    [InlineData("boss-stormbranch")]
    public async Task Handle_Shortbow_KeepsTheEquippedShield(string code)
    {
        EquipmentSlot right = CreateSlot("RIGHT_HAND");
        EquipmentSlot left = CreateSlot("LEFT_HAND");
        ItemInstance bow = CreateItemInstance("BOW");
        bow.Item.CatalogueCode = code;
        ItemInstance shield = CreateItemInstance(
            "SHIELD",
            status: ItemInstanceStatus.Equipped,
            equipment: [CreateEquipment(left.Id)]
        );
        var repository = CreateRepository(bow, shield);
        SetupSlots(repository, right);
        await CreateHandler(repository)
            .Handle(
                new EquipItemCommand(WarriorHeroId, bow.Id, right.Id),
                TestContext.Current.CancellationToken
            );
        shield.Status.Should().Be(ItemInstanceStatus.Equipped);
        repository.Verify(r => r.RemoveEquipment(It.IsAny<Equipment>()), Times.Never);
        repository.Verify(
            r =>
                r.AddEquipment(
                    It.Is<Equipment>(e => e.ItemInstanceId == bow.Id && e.SlotId == right.Id)
                ),
            Times.Once
        );
    }

    [Theory]
    [InlineData("TWO_HANDED_SWORD")]
    [InlineData("BOW")]
    [InlineData("SPEAR")]
    [InlineData("HALBERD")]
    public async Task Handle_TwoHandedWeapon_ReplacesBothHandsAndOccupiesBothSlots(string category)
    {
        EquipmentSlot rightHand = CreateSlot("RIGHT_HAND");
        EquipmentSlot leftHand = CreateSlot("LEFT_HAND");
        ItemInstance twoHandedSword = CreateItemInstance(category);
        ItemInstance shield = CreateItemInstance(
            "SHIELD",
            status: ItemInstanceStatus.Equipped,
            equipment: [CreateEquipment(leftHand.Id)]
        );
        ItemInstance sword = CreateItemInstance(
            "SWORD",
            status: ItemInstanceStatus.Equipped,
            equipment: [CreateEquipment(rightHand.Id)]
        );
        var repository = CreateRepository(twoHandedSword, shield, sword);
        SetupSlots(repository, rightHand, leftHand);
        var handler = CreateHandler(repository);

        await handler.Handle(
            new EquipItemCommand(WarriorHeroId, twoHandedSword.Id, rightHand.Id),
            TestContext.Current.CancellationToken
        );

        shield.Status.Should().Be(ItemInstanceStatus.Available);
        sword.Status.Should().Be(ItemInstanceStatus.Available);
        repository.Verify(
            repository => repository.RemoveEquipment(It.IsAny<Equipment>()),
            Times.Exactly(2)
        );
        repository.Verify(
            repository =>
                repository.AddEquipment(
                    It.Is<Equipment>(e => e.ItemInstanceId == twoHandedSword.Id)
                ),
            Times.Exactly(2)
        );
    }

    [Fact]
    public async Task Handle_Ring_OnlyOccupiesTheSelectedJewelrySlot()
    {
        EquipmentSlot jewelry1 = CreateSlot("JEWELRY_1");
        EquipmentSlot jewelry2 = CreateSlot("JEWELRY_2");
        ItemInstance ring = CreateItemInstance("RING");
        var repository = CreateRepository(ring);
        SetupSlots(repository, jewelry1, jewelry2);
        var handler = CreateHandler(repository);

        await handler.Handle(
            new EquipItemCommand(WarriorHeroId, ring.Id, jewelry2.Id),
            TestContext.Current.CancellationToken
        );

        repository.Verify(
            repository =>
                repository.AddEquipment(
                    It.Is<Equipment>(equipment => equipment.SlotId == jewelry2.Id)
                ),
            Times.Once
        );
    }

    [Theory]
    [InlineData(ItemCategory.Weapon, EquipmentSlotName.RightHand, null)]
    [InlineData(ItemCategory.Sword, EquipmentSlotName.RightHand, null)]
    [InlineData(
        ItemCategory.TwoHandedSword,
        EquipmentSlotName.RightHand,
        EquipmentSlotName.LeftHand
    )]
    [InlineData(ItemCategory.Shield, EquipmentSlotName.LeftHand, null)]
    [InlineData(ItemCategory.Armor, EquipmentSlotName.Body, null)]
    [InlineData(ItemCategory.Ring, EquipmentSlotName.Jewelry1, EquipmentSlotName.Jewelry2)]
    [InlineData(ItemCategory.Amulet, EquipmentSlotName.Jewelry1, EquipmentSlotName.Jewelry2)]
    public async Task Handle_WithEquippableCategory_RequestsItsCompatibleSlots(
        ItemCategory category,
        EquipmentSlotName firstSlot,
        EquipmentSlotName? secondSlot
    )
    {
        EquipmentSlot first = CreateSlot(firstSlot.ToCode());
        EquipmentSlot[] slots = secondSlot is { } second
            ? [first, CreateSlot(second.ToCode())]
            : [first];
        string[] expectedNames = slots.Select(slot => slot.Name).ToArray();
        ItemInstance item = CreateItemInstance(category.ToCode());
        var repository = CreateRepository(item);
        SetupSlots(repository, slots);
        var handler = CreateHandler(repository);

        await handler.Handle(
            new EquipItemCommand(WarriorHeroId, item.Id, first.Id),
            TestContext.Current.CancellationToken
        );

        repository.Verify(
            candidate =>
                candidate.GetEquipmentSlotsByNamesAsync(
                    It.Is<IReadOnlyCollection<string>>(names => names.SequenceEqual(expectedNames)),
                    It.IsAny<CancellationToken>()
                ),
            Times.Once
        );
    }

    [Fact]
    public async Task Handle_ReservedItem_RejectsTheEquipment()
    {
        EquipmentSlot rightHand = CreateSlot("RIGHT_HAND");
        ItemInstance item = CreateItemInstance("SWORD", status: ItemInstanceStatus.Reserved);
        var repository = CreateRepository(item);
        var handler = CreateHandler(repository);

        Func<Task> action = () =>
            handler.Handle(
                new EquipItemCommand(WarriorHeroId, item.Id, rightHand.Id),
                TestContext.Current.CancellationToken
            );

        await action.Should().ThrowAsync<ItemUnavailableException>();
        repository.Verify(
            repository => repository.AddEquipment(It.IsAny<Equipment>()),
            Times.Never
        );
    }

    [Fact]
    public async Task Handle_ListedItem_RejectsTheEquipment()
    {
        EquipmentSlot rightHand = CreateSlot("RIGHT_HAND");
        ItemInstance item = CreateItemInstance("SWORD");
        var repository = CreateRepository(item, isListed: true);
        var handler = CreateHandler(repository);

        Func<Task> action = () =>
            handler.Handle(
                new EquipItemCommand(WarriorHeroId, item.Id, rightHand.Id),
                TestContext.Current.CancellationToken
            );

        await action.Should().ThrowAsync<ItemUnavailableException>();
        repository.Verify(
            repository => repository.AddEquipment(It.IsAny<Equipment>()),
            Times.Never
        );
    }

    [Fact]
    public async Task Handle_HeroLevelTooLow_RejectsTheEquipment()
    {
        EquipmentSlot rightHand = CreateSlot("RIGHT_HAND");
        ItemInstance item = CreateItemInstance("SWORD", levelRequired: 4);
        var repository = CreateRepository(item);
        var handler = CreateHandler(repository);

        Func<Task> action = () =>
            handler.Handle(
                new EquipItemCommand(WarriorHeroId, item.Id, rightHand.Id),
                TestContext.Current.CancellationToken
            );

        await action.Should().ThrowAsync<ItemNotEquippableException>();
    }

    [Fact]
    public async Task Handle_HeroClassIsNotAllowed_RejectsTheEquipment()
    {
        EquipmentSlot rightHand = CreateSlot("RIGHT_HAND");
        ItemInstance item = CreateItemInstance("SWORD", classTags: ["MAGE"]);
        var repository = CreateRepository(item);
        var handler = CreateHandler(repository);

        Func<Task> action = () =>
            handler.Handle(
                new EquipItemCommand(WarriorHeroId, item.Id, rightHand.Id),
                TestContext.Current.CancellationToken
            );

        await action.Should().ThrowAsync<ItemNotEquippableException>();
    }

    [Fact]
    public async Task Handle_CategoryWithoutSlot_RejectsTheEquipment()
    {
        ItemInstance potion = CreateItemInstance("POTION");
        var repository = CreateRepository(potion);

        Func<Task> action = () =>
            CreateHandler(repository)
                .Handle(
                    new EquipItemCommand(WarriorHeroId, potion.Id, Guid.NewGuid()),
                    TestContext.Current.CancellationToken
                );

        await action.Should().ThrowAsync<ItemNotEquippableException>();
        potion.Status.Should().Be(ItemInstanceStatus.Available);
    }

    [Fact]
    public async Task Handle_MissingSlotInDatabase_FailsInsteadOfEquippingHalfAnItem()
    {
        EquipmentSlot rightHand = CreateSlot("RIGHT_HAND");
        ItemInstance twoHandedSword = CreateItemInstance("TWO_HANDED_SWORD");
        var repository = CreateRepository(twoHandedSword);
        SetupSlots(repository, rightHand);

        Func<Task> action = () =>
            CreateHandler(repository)
                .Handle(
                    new EquipItemCommand(WarriorHeroId, twoHandedSword.Id, rightHand.Id),
                    TestContext.Current.CancellationToken
                );

        await action.Should().ThrowAsync<InvalidOperationException>();
        repository.Verify(r => r.AddEquipment(It.IsAny<Equipment>()), Times.Never);
    }

    [Fact]
    public async Task Handle_HeroNotVerifiedForThePlayer_RefusesWithoutEquipping()
    {
        // Arrange: no verified hero, as for a call that bypassed the ownership check.
        var item = CreateItemInstance("SWORD");
        var repository = CreateRepository(item);
        var handler = new EquipItemCommandHandler(
            repository.Object,
            new HeroAccessContext(),
            new FixedClock()
        );

        // Act
        Func<Task> action = () =>
            handler.Handle(
                new EquipItemCommand(WarriorHeroId, item.Id, Guid.NewGuid()),
                TestContext.Current.CancellationToken
            );

        // Assert
        await action.Should().ThrowAsync<UnauthorizedException>();
        item.Status.Should().NotBe(ItemInstanceStatus.Equipped);
    }

    private static EquipItemCommandHandler CreateHandler(Mock<IInventoryRepository> repository)
    {
        // The ownership behavior verified the hero before the handler runs.
        var heroAccess = new HeroAccessContext
        {
            VerifiedHero = new HeroProfile(
                WarriorHeroId,
                3,
                new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "WARRIOR" }
            ),
        };
        return new EquipItemCommandHandler(repository.Object, heroAccess, new FixedClock());
    }

    private static Mock<IInventoryRepository> CreateRepository(
        ItemInstance item,
        ItemInstance? otherItem = null,
        ItemInstance? anotherItem = null,
        bool isListed = false
    )
    {
        var items = new[] { item, otherItem, anotherItem }
            .Where(item => item is not null)
            .Cast<ItemInstance>()
            .ToList();
        var repository = new Mock<IInventoryRepository>();
        repository
            .Setup(repository =>
                repository.GetByHeroIdForUpdateAsync(WarriorHeroId, It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(
                new Inventory
                {
                    Id = Guid.NewGuid(),
                    HeroId = WarriorHeroId,
                    ItemInstances = items,
                }
            );
        repository
            .Setup(repository =>
                repository.HasActiveMarketplaceListingAsync(item.Id, It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(isListed);
        return repository;
    }

    private static void SetupSlots(
        Mock<IInventoryRepository> repository,
        params EquipmentSlot[] slots
    ) =>
        repository
            .Setup(repository =>
                repository.GetEquipmentSlotsByNamesAsync(
                    It.IsAny<IReadOnlyCollection<string>>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(slots);

    private static EquipmentSlot CreateSlot(string name) =>
        new() { Id = Guid.NewGuid(), Name = name };

    private static Equipment CreateEquipment(Guid slotId) =>
        new()
        {
            Id = Guid.NewGuid(),
            SlotId = slotId,
            Quantity = 1,
        };

    private static ItemInstance CreateItemInstance(
        string category,
        ItemInstanceStatus status = ItemInstanceStatus.Available,
        int levelRequired = 1,
        IReadOnlyCollection<string>? classTags = null,
        ICollection<Equipment>? equipment = null
    ) =>
        new()
        {
            Id = Guid.NewGuid(),
            Status = status,
            Item = new Item
            {
                Category = new Category { Label = category },
                LevelRequired = levelRequired,
                ClassTags = (classTags ?? [])
                    .Select(tag => new ItemClassTag { ClassTag = new ClassTag { Label = tag } })
                    .ToList(),
            },
            Equipment = equipment ?? [],
        };

    private sealed class FixedClock : IClock
    {
        public DateTimeOffset UtcNow => Now;
    }
}
