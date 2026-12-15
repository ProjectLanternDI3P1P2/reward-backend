using Reward.Domain.Enums;
using Reward.Domain.Exceptions;

namespace Reward.Domain.Entities;

public sealed class RunInventorySession
{
    public Guid Id { get; set; }
    public Guid InventorySnapshotId { get; set; }
    public string Status { get; set; } = string.Empty;
    public string Phase { get; set; } = string.Empty;
    public DateTimeOffset UpdatedAt { get; set; }
    public DateTimeOffset? ClosedAt { get; set; }
    public InventorySnapshot InventorySnapshot { get; set; } = null!;
    public ICollection<RunItemState> ItemStates { get; set; } = new List<RunItemState>();
    public ICollection<RunEquipmentState> EquipmentStates { get; set; } =
        new List<RunEquipmentState>();

    public static RunInventorySession StartCombat(
        Inventory inventory,
        Guid runId,
        DateTimeOffset now
    )
    {
        var session = new RunInventorySession
        {
            Id = Guid.NewGuid(),
            InventorySnapshot = new InventorySnapshot
            {
                Id = Guid.NewGuid(),
                InventoryId = inventory.Id,
                RunId = runId,
                CreatedAt = now,
            },
            Status = RunInventorySessionStatus.Active,
            Phase = RunInventorySessionPhase.Combat,
            UpdatedAt = now,
        };

        foreach (ItemInstance instance in inventory.ItemInstances)
        {
            RunItemState runItem = session.CopyItem(instance, now);
            foreach (
                Equipment equipment in instance.Equipment.Where(x => x.HeroId == inventory.HeroId)
            )
            {
                session.CopyEquipment(equipment, runItem, now);
            }
        }

        return session;
    }

    public void EnsureActive()
    {
        if (
            ClosedAt is not null
            || !string.Equals(
                Status,
                RunInventorySessionStatus.Active,
                StringComparison.OrdinalIgnoreCase
            )
        )
        {
            throw new RunInventorySessionNotActiveException(Id);
        }
    }

    public RunItemState? GetActiveWeapon()
    {
        RunEquipmentState? equipment = EquipmentStates.SingleOrDefault(state =>
            state.Slot.Name == EquipmentSlotName.RightHand.ToCode()
        );
        if (equipment is null)
        {
            return null;
        }

        RunItemState item = GetEquipmentItem(equipment);
        return
            item.Item.Category.Label.TryToItemCategory() is ItemCategory category
            && category.IsWeapon()
            ? item
            : null;
    }

    public IEnumerable<RunItemState> GetUsableConsumables() =>
        ItemStates.Where(item => item.IsAvailableConsumable);

    public IEnumerable<RunItemState> GetEquipmentItemsExcept(Guid? excludedRunItemId) =>
        EquipmentStates
            .Select(GetEquipmentItem)
            .Where(item => item.Id != excludedRunItemId)
            .DistinctBy(item => item.Id);

    private RunItemState GetEquipmentItem(RunEquipmentState equipment)
    {
        RunItemState? item = equipment.RunItemState;
        if (
            equipment.RunInventorySessionId != Id
            || item is null
            || item.Id != equipment.RunItemStateId
            || item.RunInventorySessionId != Id
            || !ItemStates.Contains(item)
        )
        {
            throw new RunItemNotInSessionException(equipment.RunItemStateId, Id);
        }

        return item;
    }

    private RunItemState CopyItem(ItemInstance instance, DateTimeOffset now)
    {
        InventorySnapshot.ItemSnapshots.Add(
            new ItemSnapshot
            {
                Id = Guid.NewGuid(),
                ItemInstanceId = instance.Id,
                Quantity = instance.Quantity,
                CreatedAt = now,
            }
        );
        var item = new RunItemState
        {
            Id = Guid.NewGuid(),
            RunInventorySessionId = Id,
            ItemId = instance.ItemId,
            Item = instance.Item,
            ItemInstanceId = instance.Id,
            Quantity = instance.Quantity,
            State = instance.Status.ToCode(),
            UpdatedAt = now,
        };
        ItemStates.Add(item);
        return item;
    }

    private void CopyEquipment(Equipment equipment, RunItemState item, DateTimeOffset now)
    {
        InventorySnapshot.EquipmentSnapshots.Add(
            new EquipmentSnapshot
            {
                Id = Guid.NewGuid(),
                ItemInstanceId = equipment.ItemInstanceId,
                SlotId = equipment.SlotId,
                Quantity = equipment.Quantity,
            }
        );
        EquipmentStates.Add(
            new RunEquipmentState
            {
                Id = Guid.NewGuid(),
                RunInventorySessionId = Id,
                RunItemStateId = item.Id,
                RunItemState = item,
                Slot = equipment.Slot,
                Quantity = equipment.Quantity,
                UpdatedAt = now,
            }
        );
    }
}
