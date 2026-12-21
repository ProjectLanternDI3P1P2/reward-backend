using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Reward.Domain.Entities;
using Reward.Domain.Enums;
using Reward.Infrastructure.Migrations;
using Reward.Infrastructure.Persistence;
using InventoryEntity = Reward.Domain.Entities.Inventory;

namespace Reward.Test.Integration.Migrations;

public sealed class MergeDuplicateStacksMigrationTests
{
    [Fact]
    public async Task Up_DuplicateStacks_PutsThemAllInTheOldestAndKeepsTheOthers()
    {
        // Arrange: the schema of today, so that the entities of today can be saved; the SQL of the
        // migration then runs on the data a bag held before it.
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using TestDatabase database = await TestDatabase.CreateAsync(
            "reward_test_merge_stacks"
        );
        await using var context = new RewardDbContext(
            new DbContextOptionsBuilder<RewardDbContext>()
                .UseNpgsql(database.ConnectionString)
                .Options
        );
        await context.GetService<IMigrator>().MigrateAsync(cancellationToken: cancellationToken);

        DateTimeOffset now = new(2026, 12, 18, 0, 0, 0, TimeSpan.Zero);
        var category = new Category { Id = Guid.NewGuid(), Label = "POTION" };
        var rarity = new Rarity
        {
            Id = Guid.NewGuid(),
            Label = "Common",
            Rank = 1,
        };
        Item potion = CreateItem(stackable: true);
        Item vial = CreateItem(stackable: true);
        Item sword = CreateItem(stackable: false);
        InventoryEntity bag = InventoryEntity.CreateEmpty(Guid.NewGuid(), now);
        InventoryEntity otherBag = InventoryEntity.CreateEmpty(Guid.NewGuid(), now);
        ItemInstance oldest = CreateInstance(bag, potion, 1, day: 0);
        ItemInstance newer = CreateInstance(bag, potion, 2, day: 1);
        ItemInstance newest = CreateInstance(bag, potion, 3, day: 2);
        ItemInstance[] many =
        [
            .. Enumerable.Range(0, 4).Select(day => CreateInstance(otherBag, vial, 9, day)),
        ];
        ItemInstance reserved = CreateInstance(bag, potion, 4, day: 3);
        reserved.Status = ItemInstanceStatus.Reserved;
        ItemInstance firstSword = CreateInstance(bag, sword, 1, day: 0);
        ItemInstance secondSword = CreateInstance(bag, sword, 1, day: 1);
        ItemInstance elsewhere = CreateInstance(otherBag, potion, 5, day: 0);
        var use = new ConsumableUse
        {
            Id = Guid.NewGuid(),
            HeroId = bag.HeroId,
            ItemInstance = newest,
            IdempotencyKey = "use",
            CreatedAt = now,
        };
        context.AddRange(many);
        context.AddRange(oldest, newer, newest, reserved, firstSword, secondSword, elsewhere, use);
        await context.SaveChangesAsync(cancellationToken);
        context.ChangeTracker.Clear();

        // Act
        await using (
            var transaction = await context.Database.BeginTransactionAsync(cancellationToken)
        )
        {
            foreach (
                SqlOperation operation in new MergeDuplicateStacks().UpOperations.OfType<SqlOperation>()
            )
            {
                await context.Database.ExecuteSqlRawAsync(operation.Sql, cancellationToken);
            }

            await transaction.CommitAsync(cancellationToken);
        }

        // Assert
        Dictionary<Guid, int> quantities = await context.ItemInstances.ToDictionaryAsync(
            instance => instance.Id,
            instance => instance.Quantity,
            cancellationToken
        );
        quantities
            .Should()
            .BeEquivalentTo(
                new Dictionary<Guid, int>
                {
                    [oldest.Id] = 6,
                    // Above 32: never a lost unit.
                    [many[0].Id] = 36,
                    [reserved.Id] = 4,
                    [firstSword.Id] = 1,
                    [secondSword.Id] = 1,
                    [elsewhere.Id] = 5,
                }
            );
        (await context.ConsumableUses.SingleAsync(cancellationToken))
            .ItemInstanceId.Should()
            .BeNull("a use keeps no link to a stack that is gone");

        Item CreateItem(bool stackable) =>
            new()
            {
                Id = Guid.NewGuid(),
                Category = category,
                Rarity = rarity,
                Name = "Item",
                LevelRequired = 1,
                Stackable = stackable,
                CreatedAt = now,
                UpdatedAt = now,
            };

        ItemInstance CreateInstance(InventoryEntity inventory, Item item, int quantity, int day) =>
            new()
            {
                Id = Guid.NewGuid(),
                Item = item,
                Inventory = inventory,
                Status = ItemInstanceStatus.Available,
                Quantity = quantity,
                CreatedAt = now.AddDays(day),
                UpdatedAt = now.AddDays(day),
            };
    }
}
