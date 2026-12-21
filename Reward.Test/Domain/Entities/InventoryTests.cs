using FluentAssertions;
using Reward.Domain.Entities;
using Reward.Domain.Enums;
using Reward.Domain.Exceptions;

namespace Reward.Test.Domain.Entities;

public sealed class InventoryTests
{
    [Theory]
    [InlineData(true, ItemInstanceStatus.Available, 1)]
    [InlineData(false, ItemInstanceStatus.Available, 2)]
    public void ReceiveInStacks_SameItemHeld_JoinsOnlyAnAvailableStackOfAStackableItem(
        bool stackable,
        ItemInstanceStatus heldStatus,
        int expectedStacks
    )
    {
        // Arrange
        Inventory inventory = Inventory.CreateEmpty(Guid.NewGuid(), DateTimeOffset.UnixEpoch);
        var item = new Item
        {
            Id = Guid.NewGuid(),
            Stackable = stackable,
            Category = new Category { Label = "VIAL" },
        };
        ItemInstance held = CreateInstance(item, heldStatus, quantity: 1);
        ItemInstance received = CreateInstance(item, ItemInstanceStatus.Available, quantity: 2);
        inventory.ItemInstances.Add(held);

        // Act
        ItemInstance stack = inventory.ReceiveInStacks(received).Should().ContainSingle().Subject;

        // Assert
        bool joined = expectedStacks == 1;
        inventory.ItemInstances.Should().HaveCount(expectedStacks);
        stack.Should().BeSameAs(joined ? held : received);
        stack.Quantity.Should().Be(joined ? 3 : 2);
    }

    [Fact]
    public void ReceiveInStacks_UpToThirtyTwo_JoinsTheOneStack()
    {
        // Arrange
        Inventory inventory = Inventory.CreateEmpty(Guid.NewGuid(), DateTimeOffset.UnixEpoch);
        Item item = CreatePotion("POTION");
        ItemInstance held = CreateInstance(item, ItemInstanceStatus.Available, quantity: 14);
        inventory.ItemInstances.Add(held);

        // Act
        IReadOnlyList<ItemInstance> stacks = inventory.ReceiveInStacks(
            CreateInstance(item, ItemInstanceStatus.Available, quantity: 18)
        );

        // Assert
        stacks.Should().ContainSingle().Which.Should().BeSameAs(held);
        inventory.ItemInstances.Should().ContainSingle().Which.Quantity.Should().Be(32);
    }

    [Fact]
    public void ReceiveInStacks_AboveThirtyTwo_RefusesAndLeavesTheStackAlone()
    {
        // Arrange
        Inventory inventory = Inventory.CreateEmpty(Guid.NewGuid(), DateTimeOffset.UnixEpoch);
        Item item = CreatePotion("POTION");
        inventory.ItemInstances.Add(
            CreateInstance(item, ItemInstanceStatus.Available, quantity: 30)
        );

        // Act
        Action action = () =>
            inventory.ReceiveInStacks(
                CreateInstance(item, ItemInstanceStatus.Available, quantity: 3)
            );

        // Assert
        action.Should().Throw<InventoryCapacityExceededException>();
        inventory.ItemInstances.Should().ContainSingle().Which.Quantity.Should().Be(30);
    }

    [Fact]
    public void Receive_StackOfTheItemHeld_RefusesASecond()
    {
        // Arrange
        Inventory inventory = Inventory.CreateEmpty(Guid.NewGuid(), DateTimeOffset.UnixEpoch);
        Item item = CreatePotion("POTION");
        inventory.ItemInstances.Add(CreateInstance(item, ItemInstanceStatus.Reserved, 1));

        // Act
        Action action = () =>
            inventory.Receive(CreateInstance(item, ItemInstanceStatus.Available, 1));

        // Assert
        action.Should().Throw<InventoryCapacityExceededException>();
    }

    [Fact]
    public void Receive_Vial_TakesAPotionSlot()
    {
        // Arrange
        Inventory inventory = Inventory.CreateEmpty(Guid.NewGuid(), DateTimeOffset.UnixEpoch);

        // Act
        inventory.Receive(
            CreateInstance(CreatePotion("VIAL"), ItemInstanceStatus.Available, quantity: 1)
        );

        // Assert
        inventory.CountOccupiedSlots(potions: true).Should().Be(1);
        inventory.CountOccupiedSlots(potions: false).Should().Be(0);
    }

    private static Item CreatePotion(string category) =>
        new()
        {
            Id = Guid.NewGuid(),
            Name = "Health potion",
            Stackable = true,
            Category = new Category { Label = category },
        };

    [Theory]
    [InlineData("mage", 3, 2)]
    [InlineData("MAGE", 3, 2)]
    [InlineData("warrior", 4, 0)]
    public void RefillFlasks_NewRun_GivesTheChargesOfTheClass(
        string classCode,
        int life,
        int moonlight
    )
    {
        // Arrange
        Inventory inventory = Inventory.CreateEmpty(Guid.NewGuid(), DateTimeOffset.UnixEpoch);

        // Act
        inventory.RefillFlasks(Guid.NewGuid(), FlaskCharges(classCode), DateTimeOffset.UnixEpoch);

        // Assert
        QuantityOf(inventory, Flasks.LifeFlaskId).Should().Be(life);
        QuantityOf(inventory, Flasks.MoonlightFlaskId).Should().Be(moonlight);
    }

    [Fact]
    public void RefillFlasks_SameRunAgain_ChangesNothing()
    {
        // Arrange
        Inventory inventory = Inventory.CreateEmpty(Guid.NewGuid(), DateTimeOffset.UnixEpoch);
        Guid runId = Guid.NewGuid();
        inventory.RefillFlasks(runId, FlaskCharges("warrior"), DateTimeOffset.UnixEpoch);
        inventory.ItemInstances.Single().Quantity = 1;

        // Act
        IReadOnlyList<ItemInstance>? stacks = inventory.RefillFlasks(
            runId,
            FlaskCharges("warrior"),
            DateTimeOffset.UnixEpoch
        );

        // Assert
        stacks.Should().BeNull();
        QuantityOf(inventory, Flasks.LifeFlaskId).Should().Be(1);
    }

    [Fact]
    public void RefillFlasks_NextRun_SetsTheChargesBackWithoutAdding()
    {
        // Arrange
        Inventory inventory = Inventory.CreateEmpty(Guid.NewGuid(), DateTimeOffset.UnixEpoch);
        inventory.RefillFlasks(Guid.NewGuid(), FlaskCharges("warrior"), DateTimeOffset.UnixEpoch);
        ItemInstance flask = inventory.ItemInstances.Single();
        flask.Quantity = 1;

        // Act
        IReadOnlyList<ItemInstance>? stacks = inventory.RefillFlasks(
            Guid.NewGuid(),
            FlaskCharges("warrior"),
            DateTimeOffset.UnixEpoch
        );

        // Assert
        stacks.Should().ContainSingle().Which.Should().BeSameAs(flask);
        flask.Quantity.Should().Be(4);
    }

    [Fact]
    public void RefillFlasks_NoFreePotionSlot_SkipsTheMissingFlaskAndFillsTheOther()
    {
        // Arrange
        Inventory inventory = Inventory.CreateEmpty(Guid.NewGuid(), DateTimeOffset.UnixEpoch);
        inventory.PotionCapacity = 1;
        inventory.RefillFlasks(Guid.NewGuid(), FlaskCharges("warrior"), DateTimeOffset.UnixEpoch);
        inventory.ItemInstances.Single().Quantity = 0;

        // Act
        IReadOnlyList<ItemInstance>? stacks = inventory.RefillFlasks(
            Guid.NewGuid(),
            FlaskCharges("mage"),
            DateTimeOffset.UnixEpoch
        );

        // Assert
        stacks.Should().ContainSingle().Which.ItemId.Should().Be(Flasks.LifeFlaskId);
        QuantityOf(inventory, Flasks.LifeFlaskId).Should().Be(3);
        QuantityOf(inventory, Flasks.MoonlightFlaskId).Should().Be(0);
    }

    private static Dictionary<Item, int> FlaskCharges(string classCode) =>
        Flasks
            .ChargesFor(classCode)
            .ToDictionary(
                pair => new Item
                {
                    Id = pair.Key,
                    Name = "Flask",
                    Stackable = true,
                    Category = new Category { Label = "POTION" },
                },
                pair => pair.Value
            );

    private static int QuantityOf(Inventory inventory, Guid itemId) =>
        inventory.ItemInstances.Where(held => held.ItemId == itemId).Sum(held => held.Quantity);

    private static ItemInstance CreateInstance(
        Item item,
        ItemInstanceStatus status,
        int quantity
    ) =>
        new()
        {
            Id = Guid.NewGuid(),
            ItemId = item.Id,
            Item = item,
            Status = status,
            Quantity = quantity,
        };
}
