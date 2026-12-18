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
                ItemSnapshots = inventory
                    .ItemInstances.Select(instance => new ItemSnapshot
                    {
                        Id = Guid.NewGuid(),
                        ItemInstanceId = instance.Id,
                        Quantity = instance.Quantity,
                        CreatedAt = now,
                    })
                    .ToList(),
                EquipmentSnapshots = inventory
                    .ItemInstances.SelectMany(instance => instance.Equipment)
                    .Where(equipment => equipment.HeroId == inventory.HeroId)
                    .Select(equipment => new EquipmentSnapshot
                    {
                        Id = Guid.NewGuid(),
                        ItemInstanceId = equipment.ItemInstanceId,
                        SlotId = equipment.SlotId,
                        Quantity = equipment.Quantity,
                    })
                    .ToList(),
            },
            Status = RunInventorySessionStatus.Active,
            Phase = RunInventorySessionPhase.Combat,
        };
        session.Refresh(inventory, now);
        return session;
    }

    /// <summary>
    /// Brings the run up to date with the bag. A run item keeps its id as long as its instance
    /// is the same, because Combat refers to it. The first snapshot is history: it stays as is.
    /// </summary>
    public void Refresh(Inventory inventory, DateTimeOffset now)
    {
        HashSet<Guid> instanceIds = inventory.ItemInstances.Select(x => x.Id).ToHashSet();
        foreach (
            RunItemState gone in ItemStates.Where(item =>
                item.Quantity > 0
                && (item.ItemInstanceId is not Guid id || !instanceIds.Contains(id))
            )
        )
        {
            gone.Quantity = 0;
            gone.State = ItemInstanceStatus.Consumed.ToCode();
            gone.UpdatedAt = now;
        }

        EquipmentStates.Clear();
        foreach (ItemInstance instance in inventory.ItemInstances)
        {
            RunItemState item = CopyItem(instance, now);
            foreach (
                Equipment equipment in instance.Equipment.Where(x => x.HeroId == inventory.HeroId)
            )
            {
                CopyEquipment(equipment, item, now);
            }
        }

        UpdatedAt = now;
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
        RunItemState? item = ItemStates.SingleOrDefault(x => x.ItemInstanceId == instance.Id);
        if (item is null)
        {
            item = new RunItemState
            {
                Id = Guid.NewGuid(),
                RunInventorySessionId = Id,
                ItemId = instance.ItemId,
                Item = instance.Item,
                ItemInstanceId = instance.Id,
            };
            ItemStates.Add(item);
        }

        item.Quantity = instance.Quantity;
        item.State = instance.Status.ToCode();
        item.UpdatedAt = now;
        return item;
    }

    private void CopyEquipment(Equipment equipment, RunItemState item, DateTimeOffset now) =>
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
