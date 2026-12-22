using MediatR;
using Reward.Application.Features.RewardUseCase.GrantReward;
using Reward.Domain.Entities;
using Reward.Domain.Enums;
using Reward.Domain.Exceptions;
using Reward.Domain.Repositories;
using Reward.Domain.Services;
using Reward.Domain.ValueObjects;
using ILogger = Serilog.ILogger;
using RewardEntity = Reward.Domain.Entities.Reward;

namespace Reward.Application.Features.RewardUseCase.GrantEnemyLoot;

public sealed class GrantEnemyLootCommandHandler(
    ILootTableRepository lootTableRepository,
    IRewardRepository rewardRepository,
    IInventoryRepository inventoryRepository,
    LootSelectionService lootSelectionService,
    BossLootSelectionService bossLootSelectionService,
    IRandomNumberGenerator random,
    IClock clock,
    ILogger logger
) : IRequestHandler<GrantEnemyLootCommand, GrantEnemyLootResult>
{
    public async Task<GrantEnemyLootResult> Handle(
        GrantEnemyLootCommand request,
        CancellationToken cancellationToken
    )
    {
        // Only a victory earns a combat reward: nothing is drawn or persisted otherwise.
        if (request.Outcome != CombatOutcome.Won)
        {
            logger.Information(
                "No loot generated for {EnemyType} {EnemyId}: the combat ended with {Outcome}",
                request.EnemyType,
                request.EnemyId,
                request.Outcome
            );
            return new GrantEnemyLootResult(request.EnemyId, [], []);
        }

        // Heroes are handled in a stable order so concurrent deliveries lock their
        // inventories in the same order.
        IReadOnlyList<ActivityParticipant> recipients = RewardEligibilityPolicy
            .GetEligibleParticipants(request.Participants)
            .OrderBy(participant => participant.HeroId)
            .ToList();

        // Two heroes or more: the loot of the enemy is drawn once and shared out, not drawn
        // again for each of them (ADR-GLOB-015).
        if (recipients.Count > 1)
        {
            return await ShareAsync(request, recipients, cancellationToken);
        }

        // A replay is answered from the persisted rewards alone, so it still works when the
        // loot table was changed or removed since the first delivery.
        var heroLoots = new List<GrantedHeroLoot>();
        var pendingRecipients = new List<ActivityParticipant>();
        foreach (ActivityParticipant recipient in recipients)
        {
            RewardEntity? existing = await rewardRepository.GetByKeyAsync(
                RewardEntity.CreateKey(request.EnemyType, request.EnemyId, recipient.HeroId),
                cancellationToken
            );
            if (existing is null)
            {
                pendingRecipients.Add(recipient);
            }
            else
            {
                heroLoots.Add(AcknowledgeDuplicate(existing, request, recipient.HeroId));
            }
        }

        var fullInventoryHeroIds = new List<Guid>();
        if (pendingRecipients.Count > 0)
        {
            (LootTable table, RewardSource source) = await LoadLootSourceAsync(
                request,
                cancellationToken
            );

            foreach (ActivityParticipant recipient in pendingRecipients)
            {
                GrantedHeroLoot? heroLoot = await TryGrantToHeroAsync(
                    request,
                    table,
                    source,
                    recipient,
                    cancellationToken
                );
                if (heroLoot is null)
                {
                    fullInventoryHeroIds.Add(recipient.HeroId);
                }
                else
                {
                    heroLoots.Add(heroLoot);
                }
            }
        }

        return new GrantEnemyLootResult(
            request.EnemyId,
            heroLoots.OrderBy(heroLoot => heroLoot.HeroId).ToList(),
            fullInventoryHeroIds
        );
    }

    /// <summary>
    /// The enemy drops one loot, whoever fought it: each item (a stack) goes to **one** eligible
    /// hero, drawn with equal chances, never copied to the others. A stack that its hero has no
    /// room for goes to the next hero who has. A hero who gets nothing keeps an empty reward, so
    /// that a replay is answered from the persisted rewards alone, table or no table.
    /// </summary>
    private async Task<GrantEnemyLootResult> ShareAsync(
        GrantEnemyLootCommand request,
        IReadOnlyList<ActivityParticipant> recipients,
        CancellationToken cancellationToken
    )
    {
        var replayed = new List<GrantedHeroLoot>();
        foreach (Guid recipientId in recipients.Select(recipient => recipient.HeroId))
        {
            RewardEntity? existing = await rewardRepository.GetByKeyAsync(
                RewardEntity.CreateKey(request.EnemyType, request.EnemyId, recipientId),
                cancellationToken
            );
            if (existing is not null)
            {
                replayed.Add(AcknowledgeDuplicate(existing, request, recipientId));
            }
        }

        // The loot was shared out by a first delivery, in one transaction: answer from it.
        if (replayed.Count > 0)
        {
            return new GrantEnemyLootResult(
                request.EnemyId,
                replayed.OrderBy(heroLoot => heroLoot.HeroId).ToList(),
                []
            );
        }

        (LootTable table, RewardSource source) = await LoadLootSourceAsync(
            request,
            cancellationToken
        );
        // Inventories are locked in hero order, like every other delivery.
        var inventories = new Dictionary<Guid, Inventory>();
        foreach (Guid recipientId in recipients.Select(recipient => recipient.HeroId))
        {
            inventories[recipientId] = await inventoryRepository.GetByHeroIdForUpdateAsync(
                recipientId,
                cancellationToken
            )
                ?? throw new KeyNotFoundException(
                    $"Inventory for hero '{recipientId}' was not found."
                );
        }

        DateTimeOffset now = clock.UtcNow;
        IReadOnlyList<SelectedLootItem> loot = SelectLoot(request.EnemyType, table);
        // What each hero would hold, to know whether the next stack still fits.
        Dictionary<Guid, Inventory> copies = inventories.ToDictionary(
            pair => pair.Key,
            pair => CopyOf(pair.Value)
        );
        var assigned = recipients.ToDictionary(
            recipient => recipient.HeroId,
            _ => new List<SelectedLootItem>()
        );
        var unplacedFor = new List<Guid>();
        foreach (SelectedLootItem stack in loot)
        {
            int chosen = (int)random.NextInt64(recipients.Count);
            Guid? taker = null;
            for (int offset = 0; offset < recipients.Count && taker is null; offset++)
            {
                Guid candidate = recipients[(chosen + offset) % recipients.Count].HeroId;
                if (CanReceive(copies[candidate], [stack], now))
                {
                    taker = candidate;
                }
            }

            if (taker is not { } heroId)
            {
                logger.Warning(
                    "Enemy loot {EnemyId}: no eligible hero has room for {ItemId}; the stack is lost",
                    request.EnemyId,
                    stack.Item.Id
                );
                unplacedFor.Add(recipients[chosen].HeroId);
                continue;
            }

            assigned[heroId].Add(stack);
            var rehearsal = new RewardEntity { Id = Guid.NewGuid() };
            rehearsal.CreditItem(copies[heroId], stack.Item, stack.Quantity, now);
        }

        var heroLoots = new List<GrantedHeroLoot>();
        foreach (ActivityParticipant recipient in recipients)
        {
            heroLoots.Add(
                GrantShare(
                    request,
                    source,
                    recipient,
                    inventories[recipient.HeroId],
                    assigned[recipient.HeroId],
                    now
                )
            );
        }

        return new GrantEnemyLootResult(
            request.EnemyId,
            heroLoots.OrderBy(heroLoot => heroLoot.HeroId).ToList(),
            unplacedFor.Distinct().Order().ToList()
        );
    }

    private GrantedHeroLoot GrantShare(
        GrantEnemyLootCommand request,
        RewardSource source,
        ActivityParticipant recipient,
        Inventory inventory,
        IReadOnlyList<SelectedLootItem> stacks,
        DateTimeOffset now
    )
    {
        string rewardKey = RewardEntity.CreateKey(
            request.EnemyType,
            request.EnemyId,
            recipient.HeroId
        );
        var reward = new RewardEntity
        {
            Id = Guid.NewGuid(),
            HeroId = recipient.HeroId,
            RunId = request.RunId,
            RewardSourceId = source.Id,
            RewardSource = source,
            Type = RewardType.Item,
            Status = RewardStatus.Pending,
            RewardKey = rewardKey,
            // One copy of each stack, to one hero of the group.
            Distribution = RewardDistribution.Unique,
            CauseId = request.EnemyId,
            RecipientPlayerId = recipient.PlayerId,
            CreatedAt = now,
        };
        foreach (SelectedLootItem stack in stacks)
        {
            foreach (
                ItemInstance held in reward.CreditItem(inventory, stack.Item, stack.Quantity, now)
            )
            {
                inventoryRepository.AddItemInstance(held);
            }
        }

        reward.Status = RewardStatus.Applied;
        rewardRepository.Add(reward);
        logger.Information(
            "Enemy loot {RewardKey}: hero {HeroId} takes {StackCount} stack(s) of {EnemyType} {EnemyId}",
            rewardKey,
            recipient.HeroId,
            stacks.Count,
            request.EnemyType,
            request.EnemyId
        );
        return ToHeroLoot(reward, alreadyGranted: false);
    }

    private async Task<(LootTable Table, RewardSource Source)> LoadLootSourceAsync(
        GrantEnemyLootCommand request,
        CancellationToken cancellationToken
    )
    {
        string sourceName = request.EnemyType.ToCode();
        LootTable table = await lootTableRepository.GetByIdAsync(
            request.LootTableId,
            cancellationToken
        )
            ?? throw new LootTableNotFoundException(
                $"Loot table '{request.LootTableId}' was not found."
            );

        // The enemy's table must be dedicated to its kind, so a chest table never drops
        // from a monster and a monster table never drops from a boss.
        if (table.SourceType != sourceName)
        {
            throw new InvalidLootTableException(
                $"Loot table '{table.Id}' is configured for '{table.SourceType}' and cannot reward a {sourceName} enemy."
            );
        }

        RewardSource source = await rewardRepository.GetSourceByNameAsync(
            sourceName,
            cancellationToken
        )
            ?? throw new InvalidOperationException(
                $"The reward source '{sourceName}' is not configured."
            );

        return (table, source);
    }

    // Returns null when the hero inventory cannot hold all of the loot: nothing is then
    // drawn into it, persisted or left half applied.
    private async Task<GrantedHeroLoot?> TryGrantToHeroAsync(
        GrantEnemyLootCommand request,
        LootTable table,
        RewardSource source,
        ActivityParticipant recipient,
        CancellationToken cancellationToken
    )
    {
        Guid heroId = recipient.HeroId;
        string rewardKey = RewardEntity.CreateKey(request.EnemyType, request.EnemyId, heroId);

        Inventory inventory = await inventoryRepository.GetByHeroIdForUpdateAsync(
            heroId,
            cancellationToken
        ) ?? throw new KeyNotFoundException($"Inventory for hero '{heroId}' was not found.");

        // A concurrent delivery of the same operation may have been granted while this one
        // was waiting for the inventory lock.
        RewardEntity? existing = await rewardRepository.GetByKeyAsync(rewardKey, cancellationToken);
        if (existing is not null)
        {
            return AcknowledgeDuplicate(existing, request, heroId);
        }

        // Every selected item comes from the enemy's loot table, by construction.
        IReadOnlyList<SelectedLootItem> loot = SelectLoot(request.EnemyType, table);
        DateTimeOffset now = clock.UtcNow;
        if (!CanReceive(inventory, loot, now))
        {
            logger.Warning(
                "Enemy loot {RewardKey} skipped: the inventory of hero {HeroId} is full",
                rewardKey,
                heroId
            );
            return null;
        }

        var reward = new RewardEntity
        {
            Id = Guid.NewGuid(),
            HeroId = heroId,
            RunId = request.RunId,
            RewardSourceId = source.Id,
            RewardSource = source,
            Type = RewardType.Item,
            Status = RewardStatus.Pending,
            RewardKey = rewardKey,
            // Every eligible participant of the combat receives its own draw from the enemy:
            // recording the defeated enemy and the player makes it part of the run's group
            // reward distribution.
            Distribution = RewardDistribution.SharedPerParticipant,
            CauseId = request.EnemyId,
            RecipientPlayerId = recipient.PlayerId,
            CreatedAt = now,
        };
        foreach (SelectedLootItem selected in loot)
        {
            foreach (
                ItemInstance stack in reward.CreditItem(
                    inventory,
                    selected.Item,
                    selected.Quantity,
                    now
                )
            )
            {
                inventoryRepository.AddItemInstance(stack);
            }
        }

        // The reward and its items are committed in the same transaction, so a persisted
        // reward is always fully applied.
        reward.Status = RewardStatus.Applied;
        rewardRepository.Add(reward);

        logger.Information(
            "Enemy loot {RewardKey} granted to hero {HeroId} for {EnemyType} {EnemyId} from loot table {LootTableId}",
            rewardKey,
            heroId,
            request.EnemyType,
            request.EnemyId,
            table.Id
        );

        return ToHeroLoot(reward, alreadyGranted: false);
    }

    // A boss always drops a high-rarity equipment item on top of its regular draws.
    private IReadOnlyList<SelectedLootItem> SelectLoot(
        RewardSourceType enemyType,
        LootTable table
    ) =>
        enemyType == RewardSourceType.Boss
            ? bossLootSelectionService.Select(table)
            : lootSelectionService.Select(table);

    // Credits the loot to a throwaway copy of the inventory first. The real inventory is a
    // tracked entity that crediting would change, so a hero that cannot hold everything
    // would otherwise keep the part that fitted.
    private static Inventory CopyOf(Inventory inventory) =>
        new()
        {
            Id = inventory.Id,
            HeroId = inventory.HeroId,
            ItemCapacity = inventory.ItemCapacity,
            PotionCapacity = inventory.PotionCapacity,
            // The stacks are copied too: crediting loot raises the quantity of a held stack.
            ItemInstances = inventory
                .ItemInstances.Select(held => new ItemInstance
                {
                    Id = held.Id,
                    ItemId = held.ItemId,
                    Item = held.Item,
                    Status = held.Status,
                    Quantity = held.Quantity,
                    CreatedAt = held.CreatedAt,
                })
                .ToList(),
        };

    private static bool CanReceive(
        Inventory inventory,
        IReadOnlyList<SelectedLootItem> loot,
        DateTimeOffset now
    )
    {
        // Rehearse on a copy: CanReceive itself must leave the inventory it is given untouched.
        Inventory inventoryCopy = CopyOf(inventory);
        var dryRunReward = new RewardEntity { Id = Guid.NewGuid() };

        try
        {
            foreach (SelectedLootItem selected in loot)
            {
                dryRunReward.CreditItem(inventoryCopy, selected.Item, selected.Quantity, now);
            }

            return true;
        }
        catch (InventoryCapacityExceededException)
        {
            return false;
        }
    }

    private GrantedHeroLoot AcknowledgeDuplicate(
        RewardEntity existing,
        GrantEnemyLootCommand request,
        Guid heroId
    )
    {
        if (existing.Status != RewardStatus.Applied)
        {
            throw new RewardConflictException(existing.RewardKey, "exists but is not applied");
        }

        if (existing.RunId != request.RunId)
        {
            throw new RewardConflictException(
                existing.RewardKey,
                "was already granted for another run"
            );
        }

        logger.Information(
            "Duplicate enemy loot operation {RewardKey} ignored for hero {HeroId}",
            existing.RewardKey,
            heroId
        );

        return ToHeroLoot(existing, alreadyGranted: true);
    }

    private static GrantedHeroLoot ToHeroLoot(RewardEntity reward, bool alreadyGranted) =>
        new(
            reward.HeroId,
            reward.Id,
            reward
                .Items.Select(item => new GrantedRewardItem(
                    item.ItemId,
                    item.ItemInstanceId,
                    item.Quantity
                ))
                .ToList(),
            alreadyGranted
        );
}
