using FluentAssertions;
using Reward.Domain.Entities;
using Reward.Domain.Enums;
using Reward.Domain.Exceptions;

namespace Reward.Test.Domain.Entities;

public sealed class InventoryTests
{
    [Theory]
    [InlineData(true, ItemInstanceStatus.Available, 1)]
    [InlineData(true, ItemInstanceStatus.Reserved, 2)]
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
    public void ReceiveInStacks_MoreThanTheStackHolds_FillsItThenOpensStacksOfSixteen()
    {
        // Arrange
        Inventory inventory = Inventory.CreateEmpty(Guid.NewGuid(), DateTimeOffset.UnixEpoch);
        var item = new Item
        {
            Id = Guid.NewGuid(),
            Stackable = true,
            Category = new Category { Label = "POTION" },
        };
        ItemInstance full = CreateInstance(item, ItemInstanceStatus.Available, quantity: 16);
        ItemInstance held = CreateInstance(item, ItemInstanceStatus.Available, quantity: 14);
        inventory.ItemInstances.Add(full);
        inventory.ItemInstances.Add(held);

        // Act
        IReadOnlyList<ItemInstance> stacks = inventory.ReceiveInStacks(
            CreateInstance(item, ItemInstanceStatus.Available, quantity: 23)
        );

        // Assert
        stacks.Select(stack => stack.Quantity).Should().Equal(16, 16, 5);
        stacks[0].Should().BeSameAs(held);
        inventory.ItemInstances.Select(stack => stack.Quantity).Should().Equal(16, 16, 16, 5);
        inventory.ItemInstances.Select(stack => stack.Id).Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public void ReceiveInStacks_FullStackAndNoSlotLeft_Refuses()
    {
        // Arrange
        Inventory inventory = Inventory.CreateEmpty(Guid.NewGuid(), DateTimeOffset.UnixEpoch);
        inventory.PotionCapacity = 1;
        var item = new Item
        {
            Id = Guid.NewGuid(),
            Stackable = true,
            Category = new Category { Label = "POTION" },
        };
        inventory.ItemInstances.Add(
            CreateInstance(item, ItemInstanceStatus.Available, quantity: 16)
        );

        // Act
        Action action = () =>
            inventory.ReceiveInStacks(
                CreateInstance(item, ItemInstanceStatus.Available, quantity: 1)
            );

        // Assert
        action.Should().Throw<InventoryCapacityExceededException>();
    }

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
