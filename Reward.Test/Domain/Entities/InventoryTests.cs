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
