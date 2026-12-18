using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Reward.Domain.Entities;
using Reward.Domain.Enums;
using Reward.Infrastructure.Persistence;
using InventoryEntity = Reward.Domain.Entities.Inventory;

namespace Reward.Test.Integration.Inventory.Controllers;

public sealed class ConsumeConsumableIntegrationTests(InventoryControllerFixture fixture)
    : InventoryControllerTestBase(fixture)
{
    [Fact]
    public async Task Consume_FromThePublicApi_IsNoLongerPossible()
    {
        Guid heroId = Guid.NewGuid();
        Guid itemInstanceId = await SeedConsumableAsync(heroId, quantity: 2);

        HttpResponseMessage response = await Fixture.HttpClient.PostAsJsonAsync(
            $"/api/rewards/v1/heroes/{heroId}/inventory/items/{itemInstanceId}/consume",
            new { IdempotencyKey = "consume-1" },
            TestContext.Current.CancellationToken
        );

        response
            .StatusCode.Should()
            .BeOneOf(HttpStatusCode.NotFound, HttpStatusCode.MethodNotAllowed);
        (await GetQuantityAsync(itemInstanceId)).Should().Be(2);
    }

    private async Task<Guid> SeedConsumableAsync(Guid heroId, int quantity)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        var category = new Category
        {
            Id = Guid.NewGuid(),
            Label = "POTION",
            CreatedAt = now,
            UpdatedAt = now,
        };
        var rarity = new Rarity
        {
            Id = Guid.NewGuid(),
            Label = "Common",
            Color = "#FFFFFF",
            Rank = 1,
            CreatedAt = now,
            UpdatedAt = now,
        };
        var inventory = new InventoryEntity
        {
            Id = Guid.NewGuid(),
            HeroId = heroId,
            ItemCapacity = 40,
            PotionCapacity = 20,
            CreatedAt = now,
            UpdatedAt = now,
        };
        var item = new Item
        {
            Id = Guid.NewGuid(),
            Category = category,
            Rarity = rarity,
            Name = "Health Potion",
            Description = "A potion.",
            LevelRequired = 1,
            Stackable = true,
            CreatedAt = now,
            UpdatedAt = now,
        };
        var itemInstance = new ItemInstance
        {
            Id = Guid.NewGuid(),
            Item = item,
            Inventory = inventory,
            Status = ItemInstanceStatus.Available,
            Quantity = quantity,
            CreatedAt = now,
            UpdatedAt = now,
        };
        await using AsyncServiceScope scope = Fixture.Services.CreateAsyncScope();
        RewardDbContext dbContext = scope.ServiceProvider.GetRequiredService<RewardDbContext>();
        dbContext.AddRange(category, rarity, inventory, item, itemInstance);
        await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
        return itemInstance.Id;
    }

    private async Task<int> GetQuantityAsync(Guid itemInstanceId)
    {
        await using AsyncServiceScope scope = Fixture.Services.CreateAsyncScope();
        RewardDbContext dbContext = scope.ServiceProvider.GetRequiredService<RewardDbContext>();
        return await dbContext
            .ItemInstances.Where(item => item.Id == itemInstanceId)
            .Select(item => item.Quantity)
            .SingleAsync(TestContext.Current.CancellationToken);
    }
}
