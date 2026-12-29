using FluentAssertions;
using Moq;
using Reward.Application.Authorization;
using Reward.Application.Features.InventoryUseCase.GetHeroInventory;
using Reward.Application.Ports;
using Reward.Domain.Entities;
using Reward.Domain.Enums;
using Reward.Domain.Repositories;

namespace Reward.Test.Features.InventoryUseCase;

public sealed class GetHeroInventoryQueryHandlerTests
{
    [Fact]
    public async Task Handle_InventoryExists_SeparatesConsumablesAndExposesItemState()
    {
        // Arrange
        Guid heroId = Guid.NewGuid();
        Guid equippedItemId = Guid.NewGuid();
        Guid reservedPotionId = Guid.NewGuid();
        var inventory = new Inventory
        {
            Id = Guid.NewGuid(),
            HeroId = heroId,
            ItemInstances =
            [
                CreateItemInstance(
                    equippedItemId,
                    "WEAPON",
                    "Obsidian Blade",
                    "Epic",
                    ItemInstanceStatus.Available,
                    1,
                    heroId
                ),
                CreateItemInstance(
                    reservedPotionId,
                    "POTION",
                    "Health Potion",
                    "Common",
                    ItemInstanceStatus.Reserved,
                    3
                ),
            ],
        };
        var repository = new Mock<IInventoryRepository>();
        repository
            .Setup(repository => repository.GetByHeroIdAsync(heroId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(inventory);
        var handler = new GetHeroInventoryQueryHandler(repository.Object, new HeroAccessContext());

        // Act
        HeroInventory? result = await handler.Handle(
            new GetHeroInventoryQuery(heroId),
            TestContext.Current.CancellationToken
        );

        // Assert
        result.Should().NotBeNull();
        result!.HeroId.Should().Be(heroId);
        result.ActiveWeaponBaseDamage.Should().Be(0);
        result
            .Items.Should()
            .ContainSingle()
            .Which.Should()
            .BeEquivalentTo(
                new InventoryItem(
                    equippedItemId,
                    "WEAPON",
                    "Obsidian Blade",
                    "Epic",
                    "AVAILABLE",
                    1,
                    true,
                    false
                )
            );
        result
            .Consumables.Should()
            .ContainSingle()
            .Which.Should()
            .BeEquivalentTo(
                new InventoryItem(
                    reservedPotionId,
                    "POTION",
                    "Health Potion",
                    "Common",
                    "RESERVED",
                    3,
                    false,
                    true
                )
            );
    }

    [Fact]
    public async Task Handle_InventoryExists_ExposesCapacityEquipmentSlotsAndActiveWeaponDamage()
    {
        // Arrange
        Guid heroId = Guid.NewGuid();
        var rightHand = new EquipmentSlot { Id = Guid.NewGuid(), Name = "RIGHT_HAND" };
        var leftHand = new EquipmentSlot { Id = Guid.NewGuid(), Name = "LEFT_HAND" };
        var jewelry1 = new EquipmentSlot { Id = Guid.NewGuid(), Name = "JEWELRY_1" };
        var jewelry2 = new EquipmentSlot { Id = Guid.NewGuid(), Name = "JEWELRY_2" };
        ItemInstance greatsword = CreateItemInstance(
            Guid.NewGuid(),
            "TWO_HANDED_SWORD",
            "Greatsword",
            "Rare",
            ItemInstanceStatus.Equipped,
            1
        );
        greatsword.Item.BaseDamage = 24;
        greatsword.Equipment =
        [
            new Equipment { HeroId = heroId, SlotId = rightHand.Id },
            new Equipment { HeroId = heroId, SlotId = leftHand.Id },
        ];
        var inventory = new Inventory
        {
            Id = Guid.NewGuid(),
            HeroId = heroId,
            ItemCapacity = 40,
            PotionCapacity = 25,
            ItemInstances =
            [
                greatsword,
                CreateItemInstance(
                    Guid.NewGuid(),
                    "RING",
                    "Ruby Ring",
                    "Common",
                    ItemInstanceStatus.Available,
                    1
                ),
                CreateItemInstance(
                    Guid.NewGuid(),
                    "POTION",
                    "Health Potion",
                    "Common",
                    ItemInstanceStatus.Available,
                    2
                ),
            ],
        };
        var repository = new Mock<IInventoryRepository>();
        repository
            .Setup(repository => repository.GetByHeroIdAsync(heroId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(inventory);
        repository
            .Setup(repository =>
                repository.GetEquipmentSlotsByNamesAsync(
                    It.IsAny<IReadOnlyCollection<string>>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync([rightHand, leftHand, jewelry1, jewelry2]);
        var handler = new GetHeroInventoryQueryHandler(repository.Object, new HeroAccessContext());

        // Act
        HeroInventory? result = await handler.Handle(
            new GetHeroInventoryQuery(heroId),
            TestContext.Current.CancellationToken
        );

        // Assert
        result.Should().NotBeNull();
        result!
            .Capacity.Should()
            .BeEquivalentTo(
                new InventoryCapacity(new CapacityUsage(2, 40), new CapacityUsage(1, 20))
            );

        InventoryItem sword = result.Items.Single(item => item.Name == "Greatsword");
        result.ActiveWeaponBaseDamage.Should().Be(24);
        sword.IsEquipped.Should().BeTrue();
        sword
            .EquippedSlots.Select(slot => slot.Name)
            .Should()
            .BeEquivalentTo("RIGHT_HAND", "LEFT_HAND");
        sword.CompatibleSlots.Select(slot => slot.Id).Should().Equal(rightHand.Id, leftHand.Id);

        InventoryItem ring = result.Items.Single(item => item.Name == "Ruby Ring");
        ring.EquippedSlots.Should().BeEmpty();
        ring.CompatibleSlots.Select(slot => slot.Name).Should().Equal("JEWELRY_1", "JEWELRY_2");

        result.Consumables.Should().ContainSingle().Which.CompatibleSlots.Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_ItemWithModifiers_ExposesItsStats()
    {
        // Arrange
        Guid heroId = Guid.NewGuid();
        ItemInstance sword = CreateItemInstance(
            Guid.NewGuid(),
            "SWORD",
            "Sword",
            "RARE",
            ItemInstanceStatus.Available,
            1
        );
        sword.Item.Modifiers =
        [
            new ItemModifier
            {
                Modifier = new Modifier
                {
                    Stat = "SPEED",
                    Value = 1,
                    Type = "FLAT",
                },
            },
            new ItemModifier
            {
                Modifier = new Modifier
                {
                    Stat = "ATTACK",
                    Value = 6,
                    Type = "FLAT",
                },
            },
        ];
        var repository = new Mock<IInventoryRepository>();
        repository
            .Setup(repository => repository.GetByHeroIdAsync(heroId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Inventory { HeroId = heroId, ItemInstances = [sword] });
        var handler = new GetHeroInventoryQueryHandler(repository.Object, new HeroAccessContext());

        // Act
        HeroInventory? result = await handler.Handle(
            new GetHeroInventoryQuery(heroId),
            TestContext.Current.CancellationToken
        );

        // Assert
        result!
            .Items.Should()
            .ContainSingle()
            .Which.Stats.Should()
            .Equal(
                new InventoryItemStat("ATTACK", 6, "FLAT"),
                new InventoryItemStat("SPEED", 1, "FLAT")
            );
    }

    [Fact]
    public async Task Handle_VerifiedHero_ExposesItemSheetsAndWhyTheHeroCannotEquip()
    {
        // Arrange a level 3 warrior.
        Guid heroId = Guid.NewGuid();
        ItemInstance heavyAxe = CreateItemInstance(
            Guid.NewGuid(),
            "WEAPON",
            "Heavy axe",
            "Rare",
            ItemInstanceStatus.Available,
            1
        );
        heavyAxe.Item.Description = "A heavy axe.";
        heavyAxe.Item.LevelRequired = 5;
        ItemInstance staff = CreateItemInstance(
            Guid.NewGuid(),
            "WEAPON",
            "Staff",
            "Common",
            ItemInstanceStatus.Available,
            1
        );
        staff.Item.ClassTags = [new ItemClassTag { ClassTag = new ClassTag { Label = "MAGE" } }];
        // Too high as well: the class is the reason that levelling up will not lift.
        staff.Item.LevelRequired = 8;
        ItemInstance sword = CreateItemInstance(
            Guid.NewGuid(),
            "SWORD",
            "Sword",
            "Common",
            ItemInstanceStatus.Available,
            1
        );
        sword.Item.LevelRequired = 2;
        sword.Item.ClassTags = [new ItemClassTag { ClassTag = new ClassTag { Label = "WARRIOR" } }];
        ItemInstance equippedArmor = CreateItemInstance(
            Guid.NewGuid(),
            "ARMOR",
            "Old armor",
            "Common",
            ItemInstanceStatus.Equipped,
            1,
            heroId
        );
        equippedArmor.Item.LevelRequired = 9;
        ItemInstance potion = CreateItemInstance(
            Guid.NewGuid(),
            "POTION",
            "Health potion",
            "Common",
            ItemInstanceStatus.Available,
            2
        );
        potion.Item.LevelRequired = 9;
        potion.Item.Effects =
        [
            new ItemEffect(ConsumableEffectCode.RestoreHp, CombatModifierType.Percent, 25, 0),
        ];
        var repository = new Mock<IInventoryRepository>();
        repository
            .Setup(repository => repository.GetByHeroIdAsync(heroId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                new Inventory
                {
                    HeroId = heroId,
                    ItemInstances = [heavyAxe, staff, sword, equippedArmor, potion],
                }
            );
        var heroAccess = new HeroAccessContext
        {
            VerifiedHero = new HeroProfile(
                heroId,
                3,
                new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "WARRIOR" }
            ),
        };
        var handler = new GetHeroInventoryQueryHandler(repository.Object, heroAccess);

        // Act
        HeroInventory? result = await handler.Handle(
            new GetHeroInventoryQuery(heroId),
            TestContext.Current.CancellationToken
        );

        // Assert
        Dictionary<string, InventoryItem> items = result!.Items.ToDictionary(item => item.Name);
        items["Heavy axe"].Description.Should().Be("A heavy axe.");
        items["Heavy axe"].LevelRequired.Should().Be(5);
        items["Heavy axe"].EquipBlockReason.Should().Be("Requires level 5");
        items["Staff"].EquipBlockReason.Should().Be("Not for your class");
        items["Sword"].EquipBlockReason.Should().BeNull();
        items["Old armor"].EquipBlockReason.Should().BeNull("it is already equipped");
        items.Values.Should().OnlyContain(item => item.Effects.Count == 0);

        InventoryItem healthPotion = result.Consumables.Should().ContainSingle().Subject;
        healthPotion.EquipBlockReason.Should().BeNull();
        healthPotion
            .Effects.Should()
            .Equal(new InventoryItemEffect("RESTORE_HP", "PERCENT", 25, 0));
    }

    [Fact]
    public async Task Handle_NoVerifiedHero_GivesNoEquipBlockReason()
    {
        // Arrange an internal call: no player, so no verified hero.
        Guid heroId = Guid.NewGuid();
        ItemInstance heavyAxe = CreateItemInstance(
            Guid.NewGuid(),
            "WEAPON",
            "Heavy axe",
            "Rare",
            ItemInstanceStatus.Available,
            1
        );
        heavyAxe.Item.LevelRequired = 50;
        var repository = new Mock<IInventoryRepository>();
        repository
            .Setup(repository => repository.GetByHeroIdAsync(heroId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Inventory { HeroId = heroId, ItemInstances = [heavyAxe] });
        var handler = new GetHeroInventoryQueryHandler(repository.Object, new HeroAccessContext());

        // Act
        HeroInventory? result = await handler.Handle(
            new GetHeroInventoryQuery(heroId),
            TestContext.Current.CancellationToken
        );

        // Assert
        InventoryItem item = result!.Items.Should().ContainSingle().Subject;
        item.LevelRequired.Should().Be(50);
        item.EquipBlockReason.Should().BeNull();
    }

    [Fact]
    public async Task Handle_InventoryDoesNotExist_ReturnsNull()
    {
        // Arrange
        Guid heroId = Guid.NewGuid();
        var repository = new Mock<IInventoryRepository>();
        repository
            .Setup(repository => repository.GetByHeroIdAsync(heroId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((Inventory?)null);
        var handler = new GetHeroInventoryQueryHandler(repository.Object, new HeroAccessContext());

        // Act
        HeroInventory? result = await handler.Handle(
            new GetHeroInventoryQuery(heroId),
            TestContext.Current.CancellationToken
        );

        // Assert
        result.Should().BeNull();
    }

    private static ItemInstance CreateItemInstance(
        Guid id,
        string category,
        string name,
        string rarity,
        ItemInstanceStatus status,
        int quantity,
        Guid? equippedHeroId = null
    ) =>
        new()
        {
            Id = id,
            Status = status,
            Quantity = quantity,
            Item = new Item
            {
                Name = name,
                Category = new Category { Label = category },
                Rarity = new Rarity { Label = rarity },
            },
            Equipment = equippedHeroId is null
                ? []
                : [new Equipment { HeroId = equippedHeroId.Value }],
        };
}
