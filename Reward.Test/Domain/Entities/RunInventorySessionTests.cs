using FluentAssertions;
using Reward.Domain.Entities;
using Reward.Domain.Enums;

namespace Reward.Test.Domain.Entities;

public sealed class RunInventorySessionTests
{
    [Fact]
    public void StartCombat_WithTwoHandedSwordAndForeignSlot_CopiesOneStackAndOnlyTheHeroSlots()
    {
        Guid heroId = Guid.NewGuid();
        Guid runId = Guid.NewGuid();
        DateTimeOffset now = DateTimeOffset.UnixEpoch;
        var weapon = new Item
        {
            Id = Guid.NewGuid(),
            Category = new Category { Label = ItemCategory.TwoHandedSword.ToCode() },
        };
        var sword = new ItemInstance
        {
            Id = Guid.NewGuid(),
            Item = weapon,
            ItemId = weapon.Id,
            Status = ItemInstanceStatus.Equipped,
            Quantity = 1,
        };
        Equipment rightHand = CreateEquipment(sword.Id, heroId, EquipmentSlotName.RightHand);
        Equipment leftHand = CreateEquipment(sword.Id, heroId, EquipmentSlotName.LeftHand);
        Equipment foreignSlot = CreateEquipment(sword.Id, Guid.NewGuid(), EquipmentSlotName.Body);
        sword.Equipment = [rightHand, leftHand, foreignSlot];

        var potionDefinition = new Item
        {
            Id = Guid.NewGuid(),
            Category = new Category { Label = ItemCategory.Potion.ToCode() },
        };
        var potion = new ItemInstance
        {
            Id = Guid.NewGuid(),
            Item = potionDefinition,
            ItemId = potionDefinition.Id,
            Status = ItemInstanceStatus.Available,
            Quantity = 3,
        };
        var inventory = new Inventory
        {
            Id = Guid.NewGuid(),
            HeroId = heroId,
            ItemInstances = [sword, potion],
        };

        RunInventorySession session = RunInventorySession.StartCombat(inventory, runId, now);

        session.Id.Should().NotBeEmpty();
        session.InventorySnapshot.InventoryId.Should().Be(inventory.Id);
        session.InventorySnapshot.RunId.Should().Be(runId);
        session.InventorySnapshot.CreatedAt.Should().Be(now);
        session
            .InventorySnapshot.ItemSnapshots.Select(item => new
            {
                item.ItemInstanceId,
                item.Quantity,
                item.CreatedAt,
            })
            .Should()
            .BeEquivalentTo(
                new[]
                {
                    new
                    {
                        ItemInstanceId = sword.Id,
                        sword.Quantity,
                        CreatedAt = now,
                    },
                    new
                    {
                        ItemInstanceId = potion.Id,
                        potion.Quantity,
                        CreatedAt = now,
                    },
                }
            );
        session
            .InventorySnapshot.EquipmentSnapshots.Select(item => new
            {
                item.ItemInstanceId,
                item.SlotId,
                item.Quantity,
            })
            .Should()
            .BeEquivalentTo(
                new[]
                {
                    new
                    {
                        ItemInstanceId = sword.Id,
                        rightHand.SlotId,
                        rightHand.Quantity,
                    },
                    new
                    {
                        ItemInstanceId = sword.Id,
                        leftHand.SlotId,
                        leftHand.Quantity,
                    },
                }
            );

        session.ItemStates.Should().HaveCount(2);
        session.ItemStates.Should().OnlyContain(item => item.RunInventorySessionId == session.Id);
        RunItemState swordStack = session
            .ItemStates.Should()
            .ContainSingle(item => item.ItemInstanceId == sword.Id)
            .Which;
        swordStack.Id.Should().NotBeEmpty();
        swordStack.ItemId.Should().Be(sword.ItemId);
        swordStack.Quantity.Should().Be(sword.Quantity);

        session
            .EquipmentStates.Select(equipment => equipment.Slot.Id)
            .Should()
            .BeEquivalentTo([rightHand.SlotId, leftHand.SlotId]);
        session
            .EquipmentStates.Should()
            .OnlyContain(equipment =>
                equipment.RunInventorySessionId == session.Id
                && equipment.RunItemStateId == swordStack.Id
                && equipment.RunItemState == swordStack
            );
    }

    private static Equipment CreateEquipment(
        Guid itemInstanceId,
        Guid heroId,
        EquipmentSlotName slot
    )
    {
        var equipmentSlot = new EquipmentSlot { Id = Guid.NewGuid(), Name = slot.ToCode() };
        return new Equipment
        {
            Id = Guid.NewGuid(),
            HeroId = heroId,
            ItemInstanceId = itemInstanceId,
            SlotId = equipmentSlot.Id,
            Slot = equipmentSlot,
            Quantity = 1,
        };
    }
}
