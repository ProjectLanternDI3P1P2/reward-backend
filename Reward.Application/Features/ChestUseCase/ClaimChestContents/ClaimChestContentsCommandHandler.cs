using MediatR;
using Reward.Application.Messaging;
using Reward.Domain.Entities;
using Reward.Domain.Enums;
using Reward.Domain.Repositories;
using Reward.Domain.Services;
using RewardEntity = Reward.Domain.Entities.Reward;

namespace Reward.Application.Features.ChestUseCase.ClaimChestContents;

public sealed class ClaimChestContentsCommandHandler(
    IChestLootRepository chestLootRepository,
    IInventoryRepository inventoryRepository,
    IClock clock
) : IRequestHandler<ClaimChestContentsCommand, ClaimChestContentsResult>
{
    public async Task<ClaimChestContentsResult> Handle(
        ClaimChestContentsCommand request,
        CancellationToken cancellationToken
    )
    {
        // Reusing the generation lock serializes concurrent claims of the same chest,
        // and a claim with a generation still in progress: the second caller waits,
        // then sees the chest already empty.
        await chestLootRepository.AcquireGenerationLockAsync(
            request.DungeonRunId,
            request.ChestId,
            cancellationToken
        );

        ChestLootGeneration generation = await chestLootRepository.GetGenerationAsync(
            request.DungeonRunId,
            request.ChestId,
            cancellationToken
        )
            ?? throw new KeyNotFoundException(
                $"Chest '{request.ChestId}' of run '{request.DungeonRunId}' was not found."
            );
        RewardEntity reward = generation.Reward;

        // Ownership of a hero alone is insufficient. Only the original opener may
        // collect or replay a claim, even after a timeout or a failed capacity check.
        if (generation.OpenerHeroId != request.HeroId)
            throw new KeyNotFoundException("Chest unavailable for this hero.");

        if (reward.HeroId != Guid.Empty)
        {
            chestLootRepository.AddOutboxMessage(
                ChestLootOutboxMessages.CreateClaimLog(
                    request.HeroId,
                    request.DungeonRunId,
                    request.ChestId,
                    ChestLootLogOutcomes.AlreadyEmpty,
                    0,
                    clock.UtcNow
                )
            );
            return new ClaimChestContentsResult(
                request.ChestId,
                ChestState.Empty.ToCode(),
                [],
                true
            );
        }

        // Nothing else creates a hero's bag: the first chest the hero claims does, with the
        // game's full capacities. Without it a new hero could never keep any loot.
        DateTimeOffset now = clock.UtcNow;
        Inventory inventory = await inventoryRepository.GetByHeroIdForUpdateAsync(
            request.HeroId,
            cancellationToken
        ) ?? CreateInventory(request.HeroId, now);

        // Every reward must fit: the inventory throws on the first one that does not, and
        // the command transaction then rolls back so the chest keeps all its rewards.
        var stacks = new List<ItemInstance>();
        var claimedItems = new List<ClaimedChestItem>();
        foreach (RewardItem rewardItem in reward.Items.OrderBy(rewardItem => rewardItem.ItemId))
        {
            Item item = await inventoryRepository.GetItemByIdAsync(
                rewardItem.ItemId,
                cancellationToken
            ) ?? throw new KeyNotFoundException($"Item '{rewardItem.ItemId}' was not found.");

            foreach (
                ItemInstance itemInstance in CreateItemInstances(
                    reward,
                    rewardItem,
                    item,
                    inventory,
                    now
                )
            )
            {
                // What the chest gave, not what the stacks hold in total.
                int claimedQuantity = itemInstance.Quantity;
                IReadOnlyList<ItemInstance> received = inventory.ReceiveInStacks(itemInstance);
                rewardItem.ItemInstanceId ??= received[0].Id;
                stacks.AddRange(received);
                claimedItems.Add(new ClaimedChestItem(received[0].Id, item.Id, claimedQuantity));
            }
        }

        foreach (ItemInstance stack in stacks)
        {
            inventoryRepository.AddItemInstance(stack);
        }

        reward.HeroId = request.HeroId;

        chestLootRepository.AddOutboxMessage(
            ChestLootOutboxMessages.CreateClaimLog(
                request.HeroId,
                request.DungeonRunId,
                request.ChestId,
                ChestLootLogOutcomes.Claimed,
                claimedItems.Count,
                now
            )
        );

        return new ClaimChestContentsResult(
            request.ChestId,
            ChestState.Empty.ToCode(),
            claimedItems,
            false
        );
    }

    private Inventory CreateInventory(Guid heroId, DateTimeOffset now)
    {
        Inventory inventory = Inventory.CreateEmpty(heroId, now);
        inventoryRepository.AddInventory(inventory);
        return inventory;
    }

    // A stackable reward becomes one stack; any other reward takes one inventory
    // slot per unit, as items added one by one do.
    private static List<ItemInstance> CreateItemInstances(
        RewardEntity reward,
        RewardItem rewardItem,
        Item item,
        Inventory inventory,
        DateTimeOffset now
    )
    {
        if (item.Stackable)
        {
            return
            [
                CreateItemInstance(
                    reward,
                    rewardItem,
                    item,
                    inventory,
                    rewardItem.Quantity,
                    0,
                    now
                ),
            ];
        }

        return Enumerable
            .Range(0, rewardItem.Quantity)
            .Select(unit => CreateItemInstance(reward, rewardItem, item, inventory, 1, unit, now))
            .ToList();
    }

    // The generation lock and the hero of the reward stop a second claim. The key, unique per
    // unit, also makes the database refuse one, except for what joined a stack already held.
    private static ItemInstance CreateItemInstance(
        RewardEntity reward,
        RewardItem rewardItem,
        Item item,
        Inventory inventory,
        int quantity,
        int unit,
        DateTimeOffset now
    ) =>
        new()
        {
            Id = Guid.NewGuid(),
            ItemId = item.Id,
            InventoryId = inventory.Id,
            Item = item,
            Inventory = inventory,
            Status = ItemInstanceStatus.Available,
            Quantity = quantity,
            IdempotencyKey = $"{reward.RewardKey}:{rewardItem.Id}:{unit}",
            CreatedAt = now,
            UpdatedAt = now,
        };
}
