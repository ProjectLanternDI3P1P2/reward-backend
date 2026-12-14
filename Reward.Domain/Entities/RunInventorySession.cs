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
        DateTimeOffset now,
        InventorySnapshot? existingSnapshot = null
    )
    {
        var snapshot =
            existingSnapshot
            ?? new InventorySnapshot
            {
                Id = Guid.NewGuid(),
                InventoryId = inventory.Id,
                RunId = runId,
                CreatedAt = now,
            };
        var session = new RunInventorySession
        {
            Id = Guid.NewGuid(),
            InventorySnapshot = snapshot,
            Status = "ACTIVE",
            Phase = "COMBAT",
            UpdatedAt = now,
        };

        foreach (ItemInstance instance in inventory.ItemInstances)
        {
            if (existingSnapshot is null)
            {
                snapshot.ItemSnapshots.Add(
                    new ItemSnapshot
                    {
                        Id = Guid.NewGuid(),
                        ItemInstanceId = instance.Id,
                        Quantity = instance.Quantity,
                        CreatedAt = now,
                    }
                );
            }
            var runItem = new RunItemState
            {
                Id = Guid.NewGuid(),
                ItemId = instance.ItemId,
                Item = instance.Item,
                ItemInstanceId = instance.Id,
                Quantity = instance.Quantity,
                State = instance.Status.ToCode(),
                UpdatedAt = now,
            };
            session.ItemStates.Add(runItem);

            foreach (
                Equipment equipment in instance.Equipment.Where(x => x.HeroId == inventory.HeroId)
            )
            {
                if (existingSnapshot is null)
                {
                    snapshot.EquipmentSnapshots.Add(
                        new EquipmentSnapshot
                        {
                            Id = Guid.NewGuid(),
                            ItemInstanceId = instance.Id,
                            SlotId = equipment.SlotId,
                            Quantity = equipment.Quantity,
                        }
                    );
                }
                session.EquipmentStates.Add(
                    new RunEquipmentState
                    {
                        Id = Guid.NewGuid(),
                        RunItemState = runItem,
                        Slot = equipment.Slot,
                        Quantity = equipment.Quantity,
                        UpdatedAt = now,
                    }
                );
            }
        }

        return session;
    }

    public void EnsureActive()
    {
        if (
            ClosedAt is not null
            || !string.Equals(Status, "ACTIVE", StringComparison.OrdinalIgnoreCase)
        )
        {
            throw new RunInventoryException("The run inventory session is not active.");
        }
    }
}
