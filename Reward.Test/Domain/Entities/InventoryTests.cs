using FluentAssertions;
using Reward.Domain.Entities;
using Reward.Domain.Enums;

namespace Reward.Test.Domain.Entities;

public sealed class InventoryTests
{
    [Theory]
    [InlineData(true, ItemInstanceStatus.Available, 1)]
    [InlineData(true, ItemInstanceStatus.Reserved, 2)]
    [InlineData(false, ItemInstanceStatus.Available, 2)]
    public void ReceiveInStack_SameItemHeld_JoinsOnlyAnAvailableStackOfAStackableItem(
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
        ItemInstance stack = inventory.ReceiveInStack(received);

        // Assert
        bool joined = expectedStacks == 1;
        inventory.ItemInstances.Should().HaveCount(expectedStacks);
        stack.Should().BeSameAs(joined ? held : received);
        stack.Quantity.Should().Be(joined ? 3 : 2);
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
