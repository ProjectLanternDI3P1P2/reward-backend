using FluentAssertions;
using Reward.Domain.Entities;
using Reward.Domain.Enums;
using Reward.Domain.Exceptions;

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

    [Fact]
    public void Refresh_AfterTheBagChanged_FollowsItAndKeepsTheRunItemIds()
    {
        Guid heroId = Guid.NewGuid();
        DateTimeOffset start = DateTimeOffset.UnixEpoch;
        ItemInstance oldSword = CreateInstance(ItemCategory.Sword, 1);
        Equipment rightHand = CreateEquipment(oldSword.Id, heroId, EquipmentSlotName.RightHand);
        oldSword.Equipment = [rightHand];
        ItemInstance potion = CreateInstance(ItemCategory.Potion, 3);
        ItemInstance soldVial = CreateInstance(ItemCategory.Vial, 2);
        var inventory = new Inventory
        {
            Id = Guid.NewGuid(),
            HeroId = heroId,
            ItemInstances = [oldSword, potion, soldVial],
        };
        RunInventorySession session = RunInventorySession.StartCombat(
            inventory,
            Guid.NewGuid(),
            start
        );
        Guid RunIdOf(ItemInstance instance) =>
            session.ItemStates.Single(item => item.ItemInstanceId == instance.Id).Id;
        Guid oldSwordRunId = RunIdOf(oldSword);
        Guid potionRunId = RunIdOf(potion);
        Guid vialRunId = RunIdOf(soldVial);

        ItemInstance newSword = CreateInstance(ItemCategory.Sword, 1);
        newSword.Equipment =
        [
            new Equipment
            {
                HeroId = heroId,
                ItemInstanceId = newSword.Id,
                Slot = rightHand.Slot,
                Quantity = 1,
            },
        ];
        oldSword.Equipment = [];
        potion.Quantity = 1;
        potion.Status = ItemInstanceStatus.Reserved;
        inventory.ItemInstances = [oldSword, potion, newSword];
        session.Refresh(inventory, start.AddHours(1));

        session.ItemStates.Should().HaveCount(4);
        RunIdOf(oldSword).Should().Be(oldSwordRunId);
        RunItemState runPotion = session.ItemStates.Single(item => item.Id == potionRunId);
        runPotion.ItemInstanceId.Should().Be(potion.Id);
        runPotion.Quantity.Should().Be(1);
        runPotion.State.Should().Be(ItemInstanceStatus.Reserved.ToCode());
        session.ItemStates.Single(item => item.Id == vialRunId).Quantity.Should().Be(0);
        session.GetUsableConsumables().Should().BeEmpty();
        session.EquipmentStates.Should().ContainSingle();
        session.GetActiveWeapon()!.ItemInstanceId.Should().Be(newSword.Id);
        session
            .InventorySnapshot.ItemSnapshots.Select(item => (item.ItemInstanceId, item.Quantity))
            .Should()
            .BeEquivalentTo([(oldSword.Id, 1), (potion.Id, 3), (soldVial.Id, 2)]);
        session
            .InventorySnapshot.EquipmentSnapshots.Should()
            .ContainSingle()
            .Which.ItemInstanceId.Should()
            .Be(oldSword.Id);
    }

    public enum EquipmentIssue
    {
        ForeignEquipmentSession,
        MissingItemNavigation,
        MismatchedRunItemId,
        ForeignItemPresent,
        ForeignItemAbsent,
        SameSessionItemAbsent,
    }

    [Theory]
    [InlineData(EquipmentIssue.ForeignEquipmentSession)]
    [InlineData(EquipmentIssue.MissingItemNavigation)]
    [InlineData(EquipmentIssue.MismatchedRunItemId)]
    [InlineData(EquipmentIssue.ForeignItemPresent)]
    [InlineData(EquipmentIssue.ForeignItemAbsent)]
    [InlineData(EquipmentIssue.SameSessionItemAbsent)]
    public void GetActiveWeapon_WithInconsistentEquipment_RejectsIt(EquipmentIssue issue)
    {
        Guid sessionId = Guid.NewGuid();
        var item = new RunItemState
        {
            Id = Guid.NewGuid(),
            RunInventorySessionId = sessionId,
            Item = new Item { Category = new Category { Label = ItemCategory.Weapon.ToCode() } },
            Quantity = 1,
            State = ItemInstanceStatus.Equipped.ToCode(),
        };
        var equipment = new RunEquipmentState
        {
            RunInventorySessionId = sessionId,
            RunItemStateId = item.Id,
            RunItemState = item,
            Slot = new EquipmentSlot { Name = EquipmentSlotName.RightHand.ToCode() },
        };
        var session = new RunInventorySession
        {
            Id = sessionId,
            Status = RunInventorySessionStatus.Active,
            EquipmentStates = [equipment],
            ItemStates = [item],
        };
        switch (issue)
        {
            case EquipmentIssue.ForeignEquipmentSession:
                equipment.RunInventorySessionId = Guid.NewGuid();
                break;
            case EquipmentIssue.MissingItemNavigation:
                equipment.RunItemState = null!;
                break;
            case EquipmentIssue.MismatchedRunItemId:
                equipment.RunItemStateId = Guid.NewGuid();
                break;
            case EquipmentIssue.ForeignItemPresent:
                item.RunInventorySessionId = Guid.NewGuid();
                break;
            case EquipmentIssue.ForeignItemAbsent:
                item.RunInventorySessionId = Guid.NewGuid();
                session.ItemStates.Clear();
                break;
            case EquipmentIssue.SameSessionItemAbsent:
                session.ItemStates.Clear();
                break;
        }

        Action getWeapon = () => session.GetActiveWeapon();

        getWeapon.Should().Throw<RunItemNotInSessionException>();
    }

    private static ItemInstance CreateInstance(ItemCategory category, int quantity)
    {
        var item = new Item
        {
            Id = Guid.NewGuid(),
            Category = new Category { Label = category.ToCode() },
        };
        return new ItemInstance
        {
            Id = Guid.NewGuid(),
            Item = item,
            ItemId = item.Id,
            Status = ItemInstanceStatus.Available,
            Quantity = quantity,
        };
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
