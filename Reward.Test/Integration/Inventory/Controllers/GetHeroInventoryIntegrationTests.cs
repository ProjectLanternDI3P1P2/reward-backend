using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Reward.Domain.Entities;
using Reward.Domain.Enums;
using Reward.Infrastructure.Persistence;
using InventoryEntity = Reward.Domain.Entities.Inventory;

namespace Reward.Test.Integration.Inventory.Controllers;

public sealed class GetHeroInventoryIntegrationTests(InventoryControllerFixture fixture)
    : InventoryControllerTestBase(fixture)
{
    private const int SwordBaseDamage = 24;

    [Fact]
    public async Task GetByHeroId_WhenInventoryExists_ReturnsItemsConsumablesAndActiveWeaponDamage()
    {
        Guid heroId = Guid.NewGuid();
        Guid swordId = Guid.NewGuid();
        Guid potionId = Guid.NewGuid();
        await SeedInventoryAsync(heroId, swordId, potionId);

        HttpResponseMessage response = await Fixture.HttpClient.GetAsync(
            $"/api/rewards/v1/heroes/{heroId}/inventory",
            TestContext.Current.CancellationToken
        );

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        HeroInventoryResponse? body =
            await response.Content.ReadFromJsonAsync<HeroInventoryResponse>(
                TestContext.Current.CancellationToken
            );
        body.Should()
            .BeEquivalentTo(
                new HeroInventoryResponse(
                    heroId,
                    [
                        new InventoryItemResponse(
                            swordId,
                            "WEAPON",
                            "Obsidian Blade",
                            "Epic",
                            "AVAILABLE",
                            1,
                            true,
                            false
                        ),
                    ],
                    [
                        new InventoryItemResponse(
                            potionId,
                            "POTION",
                            "Health Potion",
                            "Common",
                            "RESERVED",
                            3,
                            false,
                            true
                        ),
                    ],
                    SwordBaseDamage
                )
            );
    }

    [Fact]
    public async Task GetByHeroId_ItemSheets_ExposeDescriptionLevelEffectsAndEquipBlockReason()
    {
        // Arrange a level 1 hero with a level 5 axe and a potion that restores health.
        Guid heroId = Guid.NewGuid();
        Guid potionId = Guid.NewGuid();
        Guid axeId = Guid.NewGuid();
        await SeedInventoryAsync(heroId, Guid.NewGuid(), potionId);
        await using (AsyncServiceScope scope = Fixture.Services.CreateAsyncScope())
        {
            RewardDbContext dbContext = scope.ServiceProvider.GetRequiredService<RewardDbContext>();
            Item potion = dbContext
                .ItemInstances.Where(x => x.Id == potionId)
                .Select(x => x.Item)
                .Single();
            var restoreHp = new ItemEffect(
                ConsumableEffectCode.RestoreHp,
                CombatModifierType.Percent,
                25,
                0
            );
            // The effect has its own id: Add marks it new, where the navigation alone would update it.
            dbContext.Add(restoreHp);
            potion.Effects.Add(restoreHp);
            Item sword = dbContext.Items.Single(item => item.Name == "Obsidian Blade");
            DateTimeOffset now = DateTimeOffset.UtcNow;
            dbContext.ItemInstances.Add(
                new ItemInstance
                {
                    Id = axeId,
                    InventoryId = dbContext.Inventories.Single(x => x.HeroId == heroId).Id,
                    Item = new Item
                    {
                        Id = Guid.NewGuid(),
                        CategoryId = sword.CategoryId,
                        RarityId = sword.RarityId,
                        Name = "Heavy axe",
                        Description = "A heavy axe.",
                        LevelRequired = 5,
                        CreatedAt = now,
                        UpdatedAt = now,
                    },
                    Status = ItemInstanceStatus.Available,
                    Quantity = 1,
                    CreatedAt = now,
                    UpdatedAt = now,
                }
            );
            await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        // Act
        HttpResponseMessage response = await Fixture.HttpClient.GetAsync(
            $"/api/rewards/v1/heroes/{heroId}/inventory",
            TestContext.Current.CancellationToken
        );

        // Assert the wire names.
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>(
            TestContext.Current.CancellationToken
        );
        System.Text.Json.JsonElement axe = body.GetProperty("items")
            .EnumerateArray()
            .Single(item => item.GetProperty("id").GetGuid() == axeId);
        axe.GetProperty("description").GetString().Should().Be("A heavy axe.");
        axe.GetProperty("levelRequired").GetInt32().Should().Be(5);
        axe.GetProperty("equipBlockReason").GetString().Should().Be("Requires level 5");
        axe.GetProperty("effects").GetArrayLength().Should().Be(0);

        System.Text.Json.JsonElement potionItem = body.GetProperty("consumables")[0];
        potionItem.GetProperty("description").GetString().Should().Be("A potion.");
        potionItem
            .GetProperty("equipBlockReason")
            .ValueKind.Should()
            .Be(System.Text.Json.JsonValueKind.Null);
        System.Text.Json.JsonElement effect = potionItem.GetProperty("effects")[0];
        effect.GetProperty("effect").GetString().Should().Be("RESTORE_HP");
        effect.GetProperty("valueType").GetString().Should().Be("PERCENT");
        effect.GetProperty("value").GetDecimal().Should().Be(25);
        effect.GetProperty("durationTurns").GetInt32().Should().Be(0);
    }

    [Fact]
    public async Task GetByHeroId_WhenInventoryDoesNotExist_ReturnsNotFound()
    {
        HttpResponseMessage response = await Fixture.HttpClient.GetAsync(
            $"/api/rewards/v1/heroes/{Guid.NewGuid()}/inventory",
            TestContext.Current.CancellationToken
        );

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        var body = await response.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>(
            TestContext.Current.CancellationToken
        );
        body.GetProperty("code").GetString().Should().Be("INVENTORY_NOT_CREATED");
    }

    [Fact]
    public async Task GetByHeroId_HeroOfAnotherPlayer_ReturnsNotFoundLikeAnUnknownHero()
    {
        Guid heroId = Guid.NewGuid();
        await SeedInventoryAsync(heroId, Guid.NewGuid(), Guid.NewGuid());
        HttpClient intruder = ClientAs(IntegrationHeroProfileClient.OtherUserId);

        HttpResponseMessage response = await intruder.GetAsync(
            $"/api/rewards/v1/heroes/{heroId}/inventory",
            TestContext.Current.CancellationToken
        );

        // IDOR blocked: the inventory exists, but another player cannot even learn that.
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        string body = await response.Content.ReadAsStringAsync(
            TestContext.Current.CancellationToken
        );
        body.Should().NotContain("INVENTORY_NOT_CREATED");
        body.Should().NotContain("Obsidian Blade").And.NotContain("Health Potion");
    }

    [Fact]
    public async Task RemoveItem_HeroOfAnotherPlayer_IsRefusedAndTheItemStays()
    {
        Guid heroId = Guid.NewGuid();
        Guid swordId = Guid.NewGuid();
        await SeedInventoryAsync(heroId, swordId, Guid.NewGuid());
        HttpClient intruder = ClientAs(IntegrationHeroProfileClient.OtherUserId);

        HttpResponseMessage response = await intruder.DeleteAsync(
            $"/api/rewards/v1/heroes/{heroId}/inventory/items/{swordId}",
            TestContext.Current.CancellationToken
        );

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        using IServiceScope scope = Fixture.Services.CreateScope();
        RewardDbContext dbContext = scope.ServiceProvider.GetRequiredService<RewardDbContext>();
        dbContext.ItemInstances.Any(item => item.Id == swordId).Should().BeTrue();
    }

    [Fact]
    public async Task GetByHeroId_WithoutGatewayIdentity_ReturnsUnauthorized()
    {
        Guid heroId = Guid.NewGuid();
        await SeedInventoryAsync(heroId, Guid.NewGuid(), Guid.NewGuid());
        HttpClient anonymous = ClientAs(null);

        HttpResponseMessage response = await anonymous.GetAsync(
            $"/api/rewards/v1/heroes/{heroId}/inventory",
            TestContext.Current.CancellationToken
        );

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    private HttpClient ClientAs(string? userId)
    {
        HttpClient client = Fixture.HttpClient;
        client.DefaultRequestHeaders.Remove("X-User-Id");
        if (userId is not null)
        {
            client.DefaultRequestHeaders.Add("X-User-Id", userId);
        }

        return client;
    }

    private async Task SeedInventoryAsync(Guid heroId, Guid swordId, Guid potionId)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        var weaponCategory = new Category
        {
            Id = Guid.NewGuid(),
            Label = "WEAPON",
            CreatedAt = now,
            UpdatedAt = now,
        };
        var potionCategory = new Category
        {
            Id = Guid.NewGuid(),
            Label = "POTION",
            CreatedAt = now,
            UpdatedAt = now,
        };
        var common = new Rarity
        {
            Id = Guid.NewGuid(),
            Label = "Common",
            Color = "#FFFFFF",
            Rank = 1,
            CreatedAt = now,
            UpdatedAt = now,
        };
        var epic = new Rarity
        {
            Id = Guid.NewGuid(),
            Label = "Epic",
            Color = "#A855F7",
            Rank = 4,
            CreatedAt = now,
            UpdatedAt = now,
        };
        var inventory = new InventoryEntity
        {
            Id = Guid.NewGuid(),
            HeroId = heroId,
            ItemCapacity = 20,
            PotionCapacity = 10,
            CreatedAt = now,
            UpdatedAt = now,
        };
        var sword = new Item
        {
            Id = Guid.NewGuid(),
            Category = weaponCategory,
            Rarity = epic,
            Name = "Obsidian Blade",
            Description = "A blade.",
            LevelRequired = 1,
            BaseDamage = SwordBaseDamage,
            CreatedAt = now,
            UpdatedAt = now,
        };
        var potion = new Item
        {
            Id = Guid.NewGuid(),
            Category = potionCategory,
            Rarity = common,
            Name = "Health Potion",
            Description = "A potion.",
            LevelRequired = 1,
            Stackable = true,
            CreatedAt = now,
            UpdatedAt = now,
        };
        var swordInstance = new ItemInstance
        {
            Id = swordId,
            Item = sword,
            Inventory = inventory,
            Status = ItemInstanceStatus.Available,
            Quantity = 1,
            CreatedAt = now,
            UpdatedAt = now,
        };
        var potionInstance = new ItemInstance
        {
            Id = potionId,
            Item = potion,
            Inventory = inventory,
            Status = ItemInstanceStatus.Reserved,
            Quantity = 3,
            CreatedAt = now,
            UpdatedAt = now,
        };
        var slot = new EquipmentSlot
        {
            Id = Guid.NewGuid(),
            Name = EquipmentSlotName.RightHand.ToCode(),
            CreatedAt = now,
            UpdatedAt = now,
        };
        var equipment = new Equipment
        {
            Id = Guid.NewGuid(),
            HeroId = heroId,
            ItemInstance = swordInstance,
            Slot = slot,
            Quantity = 1,
            CreatedAt = now,
            UpdatedAt = now,
        };

        await using AsyncServiceScope scope = Fixture.Services.CreateAsyncScope();
        RewardDbContext dbContext = scope.ServiceProvider.GetRequiredService<RewardDbContext>();
        dbContext.AddRange(
            weaponCategory,
            potionCategory,
            common,
            epic,
            inventory,
            sword,
            potion,
            swordInstance,
            potionInstance,
            slot,
            equipment
        );
        await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    private sealed record HeroInventoryResponse(
        Guid HeroId,
        IReadOnlyList<InventoryItemResponse> Items,
        IReadOnlyList<InventoryItemResponse> Consumables,
        int ActiveWeaponBaseDamage
    );

    private sealed record InventoryItemResponse(
        Guid Id,
        string Type,
        string Name,
        string Rarity,
        string State,
        int Quantity,
        bool IsEquipped,
        bool IsReserved
    );
}
