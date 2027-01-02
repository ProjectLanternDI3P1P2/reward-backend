using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Reward.Domain.Entities;
using Reward.Domain.Enums;
using Reward.Domain.Services;
using Reward.Infrastructure.Persistence;
using Reward.Infrastructure.Persistence.Seeding;

namespace Reward.Test.Persistence.Seeding;

public sealed class EquipmentCatalogueSeedTests
{
    private sealed class Roll(int percent, int index) : IRandomNumberGenerator
    {
        public long NextInt64(long bound) =>
            bound switch
            {
                100 => percent,
                10 => index,
                _ => 0,
            };
    }

    [Fact]
    public async Task Signatures_HaveOneThreePercentGateAndThreeDisjointPools()
    {
        await using var db = CreateContext();
        var token = TestContext.Current.CancellationToken;
        await DataSeeder.SeedCatalogueAsync(db, token);
        var table = await db
            .LootTables.Include(t => t.RarityRules)
                .ThenInclude(r => r.Entries)
                    .ThenInclude(e => e.Item)
            .SingleAsync(t => t.Id == ConsumableLootSeed.BossLootTableId, token);
        var all = new HashSet<string>();
        foreach (
            Guid? boss in new Guid?[]
            {
                BossLootSelectionService.MagmaBehemoth,
                BossLootSelectionService.CryptSovereign,
                BossLootSelectionService.AbyssalTyrant,
                Guid.NewGuid(),
                null,
            }
        )
        {
            bool known =
                boss == BossLootSelectionService.MagmaBehemoth
                || boss == BossLootSelectionService.CryptSovereign
                || boss == BossLootSelectionService.AbyssalTyrant;
            for (int index = 0; index < 10; index++)
            {
                string? code = null;
                for (int roll = 0; roll < 100; roll++)
                {
                    var normal = new LootSelectionService(new Roll(roll, index));
                    var loot = new BossLootSelectionService(normal).Select(table, boss);
                    Assert.Contains(loot, e =>
                        e.Item.Rarity.Rank >= 3
                        && !e.Item.Category.Label.ToItemCategory().IsConsumable()
                    );
                    var sig = loot.SingleOrDefault(x =>
                        x.Item.CatalogueCode?.StartsWith("boss-") == true
                    );
                    Assert.Equal(known && roll < 3, sig != null);
                    if (sig is null)
                        continue;
                    Assert.Equal(1, sig.Quantity);
                    code ??= sig.Item.CatalogueCode;
                    Assert.Equal(code, sig.Item.CatalogueCode);
                }
                if (known)
                    Assert.True(all.Add(code!));
            }
        }
        Assert.Equal(30, all.Count);
        Assert.All(EquipmentCatalogue.Items.Where(i => i.BossOnly), i =>
        {
            Assert.Contains(i.Code, all);
            Assert.NotNull(EquipmentPowers.For(i.Code));
        });
        var ordinary = EquipmentCatalogue
            .Items.Where(i => !i.BossOnly && EquipmentPowers.For(i.Code) != null)
            .ToArray();
        Assert.Equal(10, ordinary.Length);
        Assert.All(ordinary, i => Assert.True(i.Rarity is ItemRarity.Epic or ItemRarity.Legendary));
    }

    [Fact]
    public void NewTwoHandedArms_OfferATradeoffAgainstSameRarityWeaponAndShieldLoadouts()
    {
        var standard = EquipmentCatalogue.Items.Where(x => !x.BossOnly).ToArray();
        foreach (var weapon in standard.Where(x => x.Category.IsTwoHanded(x.Code)))
        {
            var alternatives = new List<EquipmentCatalogue.Definition[]>();
            foreach (
                var other in standard.Where(x => x.Rarity == weapon.Rarity && x.Category.IsWeapon())
            )
            {
                alternatives.Add([other]);
                if (!other.Category.IsTwoHanded(other.Code))
                    alternatives.AddRange(
                        standard
                            .Where(x =>
                                x.Rarity == weapon.Rarity && x.Category == ItemCategory.Shield
                            )
                            .Select(shield => new[] { other, shield })
                    );
            }
            var candidate = Score([weapon]);
            alternatives
                .Where(loadout =>
                {
                    var other = Score(loadout);
                    return other.Attack >= candidate.Attack
                        && other.Defense >= candidate.Defense
                        && other.Speed >= candidate.Speed
                        && (
                            other.Attack > candidate.Attack
                            || other.Defense > candidate.Defense
                            || other.Speed > candidate.Speed
                        );
                })
                .Should()
                .BeEmpty($"{weapon.Name} must have a reason to occupy both hands");
        }

        static (decimal Attack, decimal Defense, decimal Speed) Score(
            EquipmentCatalogue.Definition[] items
        )
        {
            decimal Bonus(string stat) =>
                items.SelectMany(x => x.Stats).Where(x => x.Stat == stat).Sum(x => x.Value);
            return (
                items.Sum(x => x.BaseDamage) + Bonus("ATTACK"),
                Bonus("DEFENSE"),
                Bonus("SPEED")
            );
        }
    }

    [Fact]
    public void WeaponProfiles_RespectAttributeAffinity()
    {
        foreach (var item in EquipmentCatalogue.Items.Where(x => x.Category.IsWeapon()))
        {
            var profile = WeaponScaling.For(item.Code);
            profile.Should().NotBeNull(item.Name);
            if (item.VisualKey == "wand" || item.Code == "boss-eclipse")
            {
                profile!.Magical.Should().BeTrue();
                profile.Intelligence.Should().BeGreaterThan(0);
                continue;
            }
            profile!.Intelligence.Should().Be(0);
            item.Stats.Should().NotContain(s => s.Stat.Contains("MANA") || s.Stat == "MAGIC_POWER");
        }
    }

    [Fact]
    public async Task ShortbowUpgrade_ReleasesOnlyDuplicateLeftHand_AndKeepsTheInstance()
    {
        await using var context = CreateContext();
        var token = TestContext.Current.CancellationToken;
        await DataSeeder.SeedCatalogueAsync(context, token);
        var now = DateTimeOffset.UtcNow;
        var bag = Inventory.CreateEmpty(Guid.NewGuid(), now);
        var bow = context.Items.Single(x => x.CatalogueCode == "boss-stormbranch");
        var held = new ItemInstance
        {
            Id = Guid.NewGuid(),
            Inventory = bag,
            Item = bow,
            Quantity = 1,
            Status = ItemInstanceStatus.Equipped,
            CreatedAt = now,
            UpdatedAt = now,
        };
        var slots = RewardFakeDataGenerator.CreateEquipmentSlots(now);
        foreach (var slot in slots.Where(x => x.Name is "LEFT_HAND" or "RIGHT_HAND"))
            context.Equipment.Add(
                new Equipment
                {
                    Id = Guid.NewGuid(),
                    HeroId = bag.HeroId,
                    Slot = slot,
                    ItemInstance = held,
                    Quantity = 1,
                    CreatedAt = now,
                    UpdatedAt = now,
                }
            );
        await context.SaveChangesAsync(token);
        await DataSeeder.SeedCatalogueAsync(context, token);
        await DataSeeder.SeedCatalogueAsync(context, token);
        context.ChangeTracker.Clear();
        var current = await context
            .Equipment.Include(e => e.Slot)
            .Include(e => e.ItemInstance)
            .SingleAsync(token);
        current.Slot.Name.Should().Be("RIGHT_HAND");
        current.ItemInstanceId.Should().Be(held.Id);
        current.ItemInstance.Status.Should().Be(ItemInstanceStatus.Equipped);
    }

    [Fact]
    public async Task Catalogue_HasVariedProfilesAndBossRewards_AndRestartsKeepTheirIdentities()
    {
        await using var context = CreateContext();
        var token = TestContext.Current.CancellationToken;
        await DataSeeder.SeedCatalogueAsync(context, token);
        var before = await context
            .Items.OrderBy(x => x.Id)
            .Select(x => new
            {
                x.Id,
                x.Name,
                x.VisualKey,
            })
            .ToListAsync(token);
        await DataSeeder.SeedCatalogueAsync(context, token);
        (
            await context
                .Items.OrderBy(x => x.Id)
                .Select(x => new
                {
                    x.Id,
                    x.Name,
                    x.VisualKey,
                })
                .ToListAsync(token)
        )
            .Should()
            .BeEquivalentTo(before);
        EquipmentCatalogue.Items.Select(x => x.Id).Should().OnlyHaveUniqueItems();
        EquipmentCatalogue.Items.Select(x => x.Code).Should().OnlyHaveUniqueItems();
        EquipmentCatalogue.Items.Select(x => x.Name).Should().OnlyHaveUniqueItems();

        var rings = EquipmentCatalogue
            .Items.Where(x =>
                !x.BossOnly && x.Category == ItemCategory.Ring && x.Rarity == ItemRarity.Rare
            )
            .ToArray();
        rings.Should().HaveCount(2);
        rings[0].Stats.Should().NotBeEquivalentTo(rings[1].Stats);
        EquipmentCatalogue
            .Items.Should()
            .OnlyContain(x => x.VisualKey.Length > 0 && x.Stats.Count > 0);
        EquipmentCatalogue
            .Items.Should()
            .OnlyContain(x => x.Stats.All(stat => stat.Stat.TryToCombatModifierStat() != null));

        var tables = await context
            .LootTables.Include(x => x.RarityRules)
                .ThenInclude(x => x.Entries)
            .ToListAsync(token);
        var bosses = EquipmentCatalogue.Items.Where(x => x.BossOnly).Select(x => x.Id).ToArray();
        bosses.Should().HaveCount(30);
        tables
            .Single(x => x.Id == ConsumableLootSeed.BossLootTableId)
            .RarityRules.SelectMany(x => x.Entries)
            .Select(x => x.ItemId)
            .Should()
            .Contain(bosses);
        tables
            .Where(x => x.SourceType != "BOSS")
            .SelectMany(x => x.RarityRules)
            .SelectMany(x => x.Entries)
            .Select(x => x.ItemId)
            .Should()
            .NotIntersectWith(bosses);
    }

    [Fact]
    public async Task BowsAndPolearms_AreReachableAndRetainBothFlatAndPercentageBonuses()
    {
        await using var context = CreateContext();
        var token = TestContext.Current.CancellationToken;
        await DataSeeder.SeedCatalogueAsync(context, token);
        await DataSeeder.SeedCatalogueAsync(context, token);
        context.ChangeTracker.Clear();
        string[] types = ["BOW", "SPEAR", "HALBERD"];
        var added = await context
            .Items.Include(x => x.Category)
            .Include(x => x.Modifiers)
                .ThenInclude(x => x.Modifier)
            .Where(x => types.Contains(x.Category.Label))
            .ToListAsync(token);
        added.Should().HaveCount(38);
        added
            .Should()
            .OnlyContain(x =>
                x.Category.Label.ToItemCategory().IsWeapon()
                && x.Category.Label.ToItemCategory().IsTwoHanded(x.CatalogueCode)
                    == (x.VisualKey != "shortbow")
            );
        added.Select(x => x.Id).Should().OnlyHaveUniqueItems();
        var tables = await context
            .LootTables.Include(x => x.RarityRules)
                .ThenInclude(x => x.Entries)
            .ToListAsync(token);
        foreach (var table in tables.Where(x => x.SourceType == "CHEST"))
            table
                .RarityRules.SelectMany(x => x.Entries)
                .Select(x => x.ItemId)
                .Should()
                .Contain(added.Where(x => !x.CatalogueCode!.StartsWith("boss-")).Select(x => x.Id));
        var stormbranch = added.Single(x => x.CatalogueCode == "boss-stormbranch");
        stormbranch
            .Modifiers.Select(x => x.Modifier)
            .Where(x => x.Stat == "SPEED")
            .Select(x => (x.Type, x.Value))
            .Should()
            .BeEquivalentTo([("PERCENT", 10m)]);
        var pike = added.Single(x => x.CatalogueCode == "boss-last-gate-pike");
        pike.Modifiers.Select(x => x.Modifier)
            .Where(x => x.Stat == "DEFENSE")
            .Select(x => (x.Type, x.Value))
            .Should()
            .BeEquivalentTo([("FLAT", 12m), ("PERCENT", 20m)]);
        added.Where(x => x.VisualKey == "shortbow").Should().HaveCount(6);
        foreach (var item in added)
            item.Category.Label.ToItemCategory()
                .GetCompatibleSlotNames(item.CatalogueCode)
                .Should()
                .HaveCount(item.VisualKey == "shortbow" ? 1 : 2);
    }

    [Fact]
    public async Task LegacyCatalogue_IsUpgradedInPlace_WithoutChangingOwnershipEquipmentOrListings()
    {
        await using var context = CreateContext();
        var token = TestContext.Current.CancellationToken;
        var now = DateTimeOffset.UtcNow;
        var categories = RewardFakeDataGenerator.CreateCategories(now);
        var rarities = RewardFakeDataGenerator.CreateRarities(now);
        context.Categories.AddRange(categories);
        context.Rarities.AddRange(rarities);
        var legacy = RewardFakeDataGenerator.GenerateLegacyItems(categories, rarities, now);
        context.Items.AddRange(legacy);
        var inventory = Inventory.CreateEmpty(Guid.NewGuid(), now);
        context.Inventories.Add(inventory);
        foreach (var item in legacy)
            inventory.ItemInstances.Add(
                new ItemInstance
                {
                    Id = Guid.NewGuid(),
                    Item = item,
                    ItemId = item.Id,
                    Inventory = inventory,
                    InventoryId = inventory.Id,
                    Quantity = item.Stackable ? 7 : 1,
                    Status = ItemInstanceStatus.Available,
                    CreatedAt = now,
                    UpdatedAt = now,
                }
            );
        var slot = RewardFakeDataGenerator
            .CreateEquipmentSlots(now)
            .First(x => x.Name == "RIGHT_HAND");
        var held = inventory.ItemInstances.First(x =>
            categories.Single(c => c.Id == x.Item.CategoryId).Label == "WEAPON"
        );
        held.Status = ItemInstanceStatus.Equipped;
        var equipment = new Equipment
        {
            Id = Guid.NewGuid(),
            HeroId = inventory.HeroId,
            ItemInstance = held,
            ItemInstanceId = held.Id,
            Slot = slot,
            SlotId = slot.Id,
            Quantity = 1,
            CreatedAt = now,
            UpdatedAt = now,
        };
        context.Equipment.Add(equipment);
        var forSale = inventory.ItemInstances.First(x => x.Id != held.Id);
        forSale.Status = ItemInstanceStatus.Reserved;
        var listing = new MarketplaceListing
        {
            Id = Guid.NewGuid(),
            ItemInstance = forSale,
            ItemInstanceId = forSale.Id,
            SellerId = inventory.HeroId,
            Quantity = 1,
            Price = 37,
            Status = MarketplaceListingStatus.Active,
            CreatedAt = now,
            UpdatedAt = now,
        };
        context.MarketplaceListings.Add(listing);
        await context.SaveChangesAsync(token);
        var originalNames = legacy.ToDictionary(x => x.Id, x => x.Name);
        var identities = legacy.ToDictionary(
            x => x.Id,
            x => (x.CategoryId, x.RarityId, x.LevelRequired)
        );
        var instances = inventory
            .ItemInstances.Select(x => (x.Id, x.ItemId, x.InventoryId, x.Quantity, x.Status))
            .ToArray();

        await DataSeeder.SeedCatalogueAsync(context, token);
        await DataSeeder.SeedCatalogueAsync(context, token);
        context.ChangeTracker.Clear();

        var upgraded = await context
            .Items.Include(x => x.Modifiers)
            .Include(x => x.Effects)
            .Where(x => identities.Keys.Contains(x.Id))
            .ToListAsync(token);
        upgraded.Should().HaveCount(40);
        foreach (var item in upgraded)
        {
            (item.CategoryId, item.RarityId, item.LevelRequired).Should().Be(identities[item.Id]);
            item.CatalogueCode.Should().NotBeNullOrEmpty();
            item.VisualKey.Should().NotBeNullOrEmpty();
            item.Name.Should().NotBe(originalNames[item.Id]);
        }
        var afterInstances = (await context.ItemInstances.ToListAsync(token)).Select(x =>
            (x.Id, x.ItemId, x.InventoryId, x.Quantity, x.Status)
        );
        afterInstances.Should().BeEquivalentTo(instances);
        var afterEquipment = await context.Equipment.SingleAsync(token);
        (
            afterEquipment.Id,
            afterEquipment.ItemInstanceId,
            afterEquipment.HeroId,
            afterEquipment.SlotId
        )
            .Should()
            .Be((equipment.Id, held.Id, inventory.HeroId, slot.Id));
        var afterListing = await context.MarketplaceListings.SingleAsync(token);
        (afterListing.Id, afterListing.ItemInstanceId, afterListing.Price, afterListing.Status)
            .Should()
            .Be((listing.Id, forSale.Id, 37m, MarketplaceListingStatus.Active));
        upgraded.Should().OnlyContain(x => x.Modifiers.Count > 0 || x.Effects.Count > 0);
    }

    [Fact]
    public async Task CustomObjectsAndSharedModifiers_ArePreserved()
    {
        await using var context = CreateContext();
        var token = TestContext.Current.CancellationToken;
        await DataSeeder.SeedCatalogueAsync(context, token);
        var authored = await context
            .Items.Include(x => x.Category)
            .Include(x => x.Rarity)
            .Include(x => x.Modifiers)
                .ThenInclude(x => x.Modifier)
            .FirstAsync(x => x.CatalogueCode == "watch-sword-1", token);
        var custom = new Item
        {
            Id = Guid.NewGuid(),
            Name = "Designer keepsake",
            Description = "Written by hand.",
            Category = authored.Category,
            Rarity = authored.Rarity,
            LevelRequired = 3,
            VisualKey = "mace",
        };
        var shared = authored.Modifiers.First().Modifier;
        custom.Modifiers.Add(
            new ItemModifier
            {
                Item = custom,
                ItemId = custom.Id,
                Modifier = shared,
                ModifierId = shared.Id,
            }
        );
        context.Items.Add(custom);
        var extra = new Modifier
        {
            Id = Guid.NewGuid(),
            Name = "SPEED +99",
            Stat = "SPEED",
            Value = 99,
            Type = "FLAT",
        };
        context.Modifiers.Add(extra);
        context
            .Set<ItemModifier>()
            .Add(
                new ItemModifier
                {
                    Item = authored,
                    ItemId = authored.Id,
                    Modifier = extra,
                    ModifierId = extra.Id,
                }
            );
        await context.SaveChangesAsync(token);

        await DataSeeder.SeedCatalogueAsync(context, token);

        custom.Name.Should().Be("Designer keepsake");
        custom.Description.Should().Be("Written by hand.");
        custom.LevelRequired.Should().Be(3);
        custom.VisualKey.Should().Be("mace");
        custom.Modifiers.Single().Modifier.Value.Should().Be(shared.Value);
        authored
            .Modifiers.Select(m => m.Modifier.Stat)
            .Should()
            .BeEquivalentTo(["ATTACK", "CRIT_CHANCE", "ACCURACY"]);
        authored.Modifiers.Should().Contain(m => m.ModifierId == shared.Id);
    }

    private static RewardDbContext CreateContext() =>
        new(
            new DbContextOptionsBuilder<RewardDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options
        );
}
