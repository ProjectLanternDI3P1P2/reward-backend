using Microsoft.EntityFrameworkCore;
using Reward.Domain.Entities;
using Reward.Domain.Enums;
using Reward.Domain.Services;

namespace Reward.Infrastructure.Persistence.Seeding;

/// <summary>Upserts authored definitions and upgrades recognized Bogus rows in place.</summary>
public static class EquipmentCatalogueSeed
{
    public static async Task SeedAsync(RewardDbContext context, CancellationToken token)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        var categories = await context.Categories.ToDictionaryAsync(x => x.Label, token);
        var rarities = await context.Rarities.ToDictionaryAsync(x => x.Label, token);
        var items = await context
            .Items.Include(x => x.Category)
            .Include(x => x.Rarity)
            .Include(x => x.Modifiers)
                .ThenInclude(x => x.Modifier)
            .Include(x => x.Effects)
            .ToListAsync(token);
        var modifiers = await context.Modifiers.ToDictionaryAsync(x => x.Name, token);

        foreach (var definition in EquipmentCatalogue.Items)
        {
            Item? item = items.SingleOrDefault(x => x.Id == definition.Id);
            if (item is null)
            {
                item = new Item
                {
                    Id = definition.Id,
                    Category = categories[definition.Category.ToCode()],
                    Rarity = rarities[definition.Rarity.ToString()],
                    CreatedAt = now,
                    LevelRequired = definition.LevelRequired,
                };
                context.Items.Add(item);
                items.Add(item);
            }
            Apply(item, definition);
        }

        // Recreate only the old names for exact identification. Never identify designer rows by
        // their category, description or a broad name pattern. No item or instance is deleted.
        var legacyNames = RewardFakeDataGenerator
            .GenerateLegacyItems(
                RewardFakeDataGenerator.CreateCategories(now),
                RewardFakeDataGenerator.CreateRarities(now),
                now
            )
            .Select(x => x.Name)
            .ToHashSet(StringComparer.Ordinal);
        var definitions = EquipmentCatalogue.Items.ToDictionary(x => x.Code);
        foreach (Item item in items.OrderBy(x => x.Id))
        {
            if (item.CatalogueCode is { } code && definitions.TryGetValue(code, out var authored))
            {
                if (item.Id != authored.Id)
                    Apply(item, authored);
                continue;
            }
            if (!legacyNames.Contains(item.Name))
                continue;

            ItemCategory? category = item.Category.Label.TryToItemCategory();
            var candidates = EquipmentCatalogue
                .Items.Where(x =>
                    !x.BossOnly
                    && x.Category == category
                    && x.Rarity.ToString() == item.Rarity.Label
                )
                .ToArray();
            if (candidates.Length > 0)
            {
                // Stable across restarts without relying on database row order or mutable names.
                uint index = Convert.ToUInt32(item.Id.ToString("N")[..8], 16);
                Apply(item, candidates[index % (uint)candidates.Length]);
            }
            else if (category is ItemCategory.Potion or ItemCategory.Vial)
            {
                // Old fake consumables remain in their bags, with the same rarity and quantity,
                // but now have a real effect. They are not added back to loot tables.
                Guid templateId =
                    category == ItemCategory.Potion
                        ? ConsumableCatalogueSeed.HealthPotionId
                        : ConsumableCatalogueSeed.StrengthVialId;
                Item template = items.Single(x => x.Id == templateId);
                item.Name = template.Name;
                item.Description = template.Description;
                item.VisualKey = template.VisualKey;
                item.CatalogueCode = $"legacy-consumable-{templateId:N}";
                item.UpdatedAt = now;
                if (item.Effects.Count == 0)
                    foreach (ItemEffect effect in template.Effects)
                    {
                        var copy = new ItemEffect(
                            effect.EffectCode,
                            effect.ValueType,
                            effect.Value,
                            effect.DurationTurns
                        );
                        item.Effects.Add(copy);
                        context.ItemEffects.Add(copy);
                    }
            }
        }
        await context.SaveChangesAsync(token);

        // Free only the obsolete second slot. Keep the instance, its right hand, and all history.
        var shortbows = items
            .Where(x => WeaponScaling.IsShortbow(x.CatalogueCode))
            .Select(x => x.Id)
            .ToArray();
        var left = EquipmentSlotName.LeftHand.ToCode();
        var right = EquipmentSlotName.RightHand.ToCode();
        var redundant = await context
            .Equipment.Where(e =>
                e.Slot.Name == left
                && shortbows.Contains(e.ItemInstance.ItemId)
                && context.Equipment.Any(main =>
                    main.HeroId == e.HeroId
                    && main.ItemInstanceId == e.ItemInstanceId
                    && main.Slot.Name == right
                )
            )
            .ToListAsync(token);
        context.Equipment.RemoveRange(redundant);

        // Old rewards retain their historical display name, quantity and recipient. Backfill
        // only missing presentation metadata, so replay no longer guesses a type from text.
        var rewardItems = await context
            .RewardItems.Where(x => x.ItemTypeSnapshot == "" || x.ItemVisualKeySnapshot == "")
            .Include(x => x.Item)
                .ThenInclude(x => x.Category)
            .ToListAsync(token);
        foreach (var rewardItem in rewardItems)
        {
            if (rewardItem.ItemTypeSnapshot.Length == 0)
                rewardItem.ItemTypeSnapshot = rewardItem.Item.Category.Label;
            if (rewardItem.ItemVisualKeySnapshot.Length == 0)
                rewardItem.ItemVisualKeySnapshot = rewardItem.Item.VisualKey;
        }
        await context.SaveChangesAsync(token);

        void Apply(Item item, EquipmentCatalogue.Definition definition)
        {
            bool changed =
                item.CatalogueCode != definition.Code
                || item.Name != definition.Name
                || item.Description != definition.Description
                || item.VisualKey != definition.VisualKey
                || item.BaseDamage != definition.BaseDamage;
            item.CatalogueCode = definition.Code;
            item.Name = definition.Name;
            item.Description = definition.Description;
            item.VisualKey = definition.VisualKey;
            item.BaseDamage = definition.BaseDamage;
            // Existing level requirements, category, rarity and class restrictions stay intact.
            var current = item
                .Modifiers.Select(x => x.Modifier)
                .Select(x => (x.Stat, x.Value, x.Type))
                .OrderBy(x => x.Stat)
                .ThenBy(x => x.Type)
                .ThenBy(x => x.Value)
                .ToArray();
            var desired = definition
                .Stats.Select(x => (x.Stat, x.Value, x.Type))
                .OrderBy(x => x.Stat)
                .ThenBy(x => x.Type)
                .ThenBy(x => x.Value)
                .ToArray();
            if (!current.SequenceEqual(desired))
            {
                changed = true;
                var target = new List<Modifier>();
                foreach (ItemStat stat in definition.Stats)
                {
                    string suffix = stat.Type == ItemStatRules.PercentType ? "%" : "";
                    string name =
                        $"{stat.Stat} {(stat.Value >= 0 ? "+" : "")}{stat.Value:0.##}{suffix}";
                    if (!modifiers.TryGetValue(name, out Modifier? modifier))
                    {
                        modifier = new Modifier
                        {
                            Id = Guid.NewGuid(),
                            Name = name,
                            Stat = stat.Stat,
                            Value = stat.Value,
                            Type = stat.Type,
                            CreatedAt = now,
                            UpdatedAt = now,
                        };
                        modifiers.Add(name, modifier);
                        context.Modifiers.Add(modifier);
                    }
                    target.Add(modifier);
                }
                foreach (
                    var link in item
                        .Modifiers.Where(x => target.All(m => m.Id != x.ModifierId))
                        .ToArray()
                )
                {
                    context.Set<ItemModifier>().Remove(link);
                    item.Modifiers.Remove(link);
                }
                foreach (
                    Modifier modifier in target.Where(m =>
                        item.Modifiers.All(x => x.ModifierId != m.Id)
                    )
                )
                {
                    var link = new ItemModifier
                    {
                        ItemId = item.Id,
                        Item = item,
                        ModifierId = modifier.Id,
                        Modifier = modifier,
                    };
                    context.Set<ItemModifier>().Add(link);
                }
            }
            if (changed)
                item.UpdatedAt = now;
        }
    }
}
