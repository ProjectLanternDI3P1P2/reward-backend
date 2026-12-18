using Microsoft.EntityFrameworkCore;
using Reward.Domain.Entities;
using Reward.Domain.Enums;

namespace Reward.Infrastructure.Persistence.Seeding;

/// <summary>Stable development fixture for the combat inventory RPCs.</summary>
public static class CombatInventorySeed
{
    public static readonly Guid HeroId = Guid.Parse("cb000000-0000-4000-8000-000000000001");
    public static readonly Guid RunId = Guid.Parse("cb000000-0000-4000-8000-000000000002");
    public static readonly Guid WeaponInstanceId = Guid.Parse(
        "cb000000-0000-4000-8000-000000000003"
    );
    public static readonly Guid PotionInstanceId = Guid.Parse(
        "cb000000-0000-4000-8000-000000000004"
    );
    public static readonly Guid WeaponItemId = Guid.Parse("cb000000-0000-4000-8000-000000000005");
    public static readonly Guid PotionItemId = Guid.Parse("cb000000-0000-4000-8000-000000000006");

    public static readonly Guid HealthPotionInstanceId = Guid.Parse(
        "cb000000-0000-4000-8000-000000000021"
    );
    public static readonly Guid StrengthVialInstanceId = Guid.Parse(
        "cb000000-0000-4000-8000-000000000022"
    );

    private const string WeaponDescription =
        "A blunt practice blade. Light enough for a first fight.";
    private const string PotionDescription =
        "A watered-down practice potion. It tastes of nothing and does nothing.";

    public static async Task SeedAsync(RewardDbContext context, CancellationToken cancellationToken)
    {
        if (!await context.Inventories.AnyAsync(x => x.HeroId == HeroId, cancellationToken))
        {
            await SeedHeroAsync(context, cancellationToken);
        }

        await DataSeeder.FillEmptyDescriptionsAsync(
            context,
            new Dictionary<Guid, string>
            {
                [WeaponItemId] = WeaponDescription,
                [PotionItemId] = PotionDescription,
            },
            cancellationToken
        );

        Guid inventoryId = await context
            .Inventories.Where(x => x.HeroId == HeroId)
            .Select(x => x.Id)
            .SingleAsync(cancellationToken);
        (Guid InstanceId, Guid ItemId, int Quantity)[] stacks =
        [
            (HealthPotionInstanceId, ConsumableCatalogueSeed.HealthPotionId, 2),
            (StrengthVialInstanceId, ConsumableCatalogueSeed.StrengthVialId, 1),
        ];
        Guid[] ids = stacks.Select(stack => stack.InstanceId).ToArray();
        List<Guid> existing = await context
            .ItemInstances.Where(x => ids.Contains(x.Id))
            .Select(x => x.Id)
            .ToListAsync(cancellationToken);
        DateTimeOffset now = DateTimeOffset.UtcNow;
        foreach (var stack in stacks.Where(stack => !existing.Contains(stack.InstanceId)))
        {
            context.ItemInstances.Add(
                new ItemInstance
                {
                    Id = stack.InstanceId,
                    InventoryId = inventoryId,
                    ItemId = stack.ItemId,
                    Quantity = stack.Quantity,
                    Status = ItemInstanceStatus.Available,
                    CreatedAt = now,
                    UpdatedAt = now,
                }
            );
        }

        await context.SaveChangesAsync(cancellationToken);
    }

    private static async Task SeedHeroAsync(
        RewardDbContext context,
        CancellationToken cancellationToken
    )
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        string common = ItemRarity.Common.ToString();
        string weaponCode = ItemCategory.Weapon.ToCode();
        string potionCode = ItemCategory.Potion.ToCode();
        string rightHand = EquipmentSlotName.RightHand.ToCode();
        Category weaponCategory = await context.Categories.SingleAsync(
            x => x.Label == weaponCode,
            cancellationToken
        );
        Category potionCategory = await context.Categories.SingleAsync(
            x => x.Label == potionCode,
            cancellationToken
        );
        Rarity rarity = await context.Rarities.SingleAsync(
            x => x.Label == common,
            cancellationToken
        );
        EquipmentSlot slot = await context.EquipmentSlots.SingleAsync(
            x => x.Name == rightHand,
            cancellationToken
        );

        var inventory = new Inventory
        {
            Id = Guid.NewGuid(),
            HeroId = HeroId,
            ItemCapacity = Inventory.MaximumItemSlots,
            PotionCapacity = Inventory.MaximumPotionSlots,
            CreatedAt = now,
            UpdatedAt = now,
        };
        var weapon = new Item
        {
            Id = WeaponItemId,
            Category = weaponCategory,
            Rarity = rarity,
            Name = "Training sword",
            Description = WeaponDescription,
            LevelRequired = 1,
            BaseDamage = 20,
            CreatedAt = now,
            UpdatedAt = now,
            Modifiers =
            [
                CreateAttackModifier("Training bonus", "FLAT", 3, now),
                CreateAttackModifier("Training boost", "PERCENT", 10, now),
            ],
        };
        var potion = new Item
        {
            Id = PotionItemId,
            Category = potionCategory,
            Rarity = rarity,
            Name = "Training potion",
            Description = PotionDescription,
            LevelRequired = 1,
            Stackable = true,
            CreatedAt = now,
            UpdatedAt = now,
        };
        var weaponInstance = new ItemInstance
        {
            Id = WeaponInstanceId,
            Item = weapon,
            Quantity = 1,
            Status = ItemInstanceStatus.Equipped,
            CreatedAt = now,
            UpdatedAt = now,
            Equipment =
            [
                new Equipment
                {
                    Id = Guid.NewGuid(),
                    HeroId = HeroId,
                    Slot = slot,
                    Quantity = 1,
                    CreatedAt = now,
                    UpdatedAt = now,
                },
            ],
        };
        inventory.ItemInstances.Add(weaponInstance);
        inventory.ItemInstances.Add(
            new ItemInstance
            {
                Id = PotionInstanceId,
                Item = potion,
                Quantity = 2,
                Status = ItemInstanceStatus.Available,
                CreatedAt = now,
                UpdatedAt = now,
            }
        );
        context.Inventories.Add(inventory);
        await context.SaveChangesAsync(cancellationToken);
    }

    private static ItemModifier CreateAttackModifier(
        string name,
        string type,
        decimal value,
        DateTimeOffset now
    ) =>
        new()
        {
            Modifier = new Modifier
            {
                Id = Guid.NewGuid(),
                Name = name,
                Stat = "ATTACK",
                Type = type,
                Value = value,
                CreatedAt = now,
                UpdatedAt = now,
            },
        };
}
