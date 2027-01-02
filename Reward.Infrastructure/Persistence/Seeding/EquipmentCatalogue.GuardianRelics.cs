using Reward.Domain.Enums;
using Reward.Domain.Services;

namespace Reward.Infrastructure.Persistence.Seeding;

public static partial class EquipmentCatalogue
{
    private static Definition[] GuardianRelics() =>
        [
            new(
                9012,
                "boss-emberheart",
                "Emberheart amulet",
                "The last coal from the Behemoth's furnace burns against your skin.",
                ItemCategory.Amulet,
                ItemRarity.Legendary,
                "amulet-topaz",
                0,
                [new(ItemStatRules.MaxHp, 12), new(ItemStatRules.MagicResistance, 4)],
                true
            ),
            new(
                9013,
                "boss-crown-thorns",
                "Crown of Thorns",
                "A barbed signet of black iron. Each barb mirrors a drop of blood.",
                ItemCategory.Ring,
                ItemRarity.Epic,
                "ring-emerald",
                0,
                [new(ItemStatRules.Thorns, 14), new(ItemStatRules.CritChance, 6)],
                true
            ),
            new(
                9014,
                "boss-soulreaver",
                "Soulreaver axe",
                "A funerary axe that grows heavier with each soul it takes.",
                ItemCategory.Weapon,
                ItemRarity.Legendary,
                "axe",
                16,
                [
                    new(ItemStatRules.Strength, 3),
                    new(ItemStatRules.Penetration, 4),
                    new(ItemStatRules.Speed, -2),
                ],
                true
            ),
            new(
                9015,
                "boss-singularity",
                "Arcane Singularity",
                "A wand built around a tiny, hungry star.",
                ItemCategory.Weapon,
                ItemRarity.Legendary,
                "wand",
                14,
                [new(ItemStatRules.MagicPower, 4), new(ItemStatRules.MaxMana, 8)],
                true
            ),
            new(
                9016,
                "boss-bastion",
                "Bastion of Ashes",
                "A shield forged beneath the caldera. Warm ash seals a defender's wounds.",
                ItemCategory.Shield,
                ItemRarity.Epic,
                "guard-shield",
                0,
                [
                    new(ItemStatRules.Defense, 10),
                    new(ItemStatRules.BlockChance, 20),
                    new(ItemStatRules.BlockPower, 6),
                    new(ItemStatRules.Speed, -1),
                ],
                true
            ),
            new(
                9017,
                "boss-bloodpact",
                "Bloodpact ring",
                "A red stone worn by the Sovereign's sworn executioners.",
                ItemCategory.Ring,
                ItemRarity.Epic,
                "ring-ruby",
                0,
                [new(ItemStatRules.Strength, 2), new(ItemStatRules.CritDamage, 10)],
                true
            ),
            new(
                9018,
                "boss-eclipse",
                "Eclipse bow",
                "A magical longbow strung with moonlight. Intelligence guides the shot. Occupies both hands.",
                ItemCategory.Bow,
                ItemRarity.Legendary,
                "longbow",
                20,
                [
                    new(ItemStatRules.MagicPower, 5),
                    new(ItemStatRules.Intelligence, 3),
                    new(ItemStatRules.Accuracy, 4),
                ],
                true
            ),
            new(
                9019,
                "boss-titan",
                "Titan's Resolve",
                "Weighted mail once worn by the guards of the magma vault.",
                ItemCategory.Armor,
                ItemRarity.Legendary,
                "traveler-garb",
                0,
                [
                    new(ItemStatRules.Defense, 9),
                    new(ItemStatRules.Endurance, 4),
                    new(ItemStatRules.Speed, -2),
                ],
                true
            ),
            new(
                9020,
                "boss-cinderblade",
                "Cinderblade",
                "The blade glows white as the wielder's pulse quickens.",
                ItemCategory.Weapon,
                ItemRarity.Epic,
                "sword",
                13,
                [new(ItemStatRules.Attack, 4), new(ItemStatRules.CritChance, 5)],
                true
            ),
            new(
                9021,
                "boss-slagplate",
                "Slagplate cuirass",
                "Splinters of cooling stone break free under heavy blows.",
                ItemCategory.Armor,
                ItemRarity.Epic,
                "forester-tunic",
                0,
                [
                    new(ItemStatRules.Defense, 8),
                    new(ItemStatRules.MaxHp, 14),
                    new(ItemStatRules.Speed, -1),
                ],
                true
            ),
            new(
                9022,
                "boss-caldera",
                "Caldera band",
                "A tiny fault in this ring hides a vein of molten glass.",
                ItemCategory.Ring,
                ItemRarity.Rare,
                "ring-topaz",
                0,
                [new(ItemStatRules.Defense, 2), new(ItemStatRules.MaxHp, 8)],
                true
            ),
            new(
                9023,
                "boss-votive",
                "Votive wand",
                "A ceremonial focus used by the last healers of the crypt.",
                ItemCategory.Weapon,
                ItemRarity.Epic,
                "wand",
                12,
                [
                    new(ItemStatRules.MagicPower, 3),
                    new(ItemStatRules.HealingPower, 12),
                    new(ItemStatRules.MaxMana, 5),
                ],
                true
            ),
            new(
                9024,
                "boss-dirge",
                "Dirge twinblade",
                "Its two edges sing a lament that dulls the enemy's will to fight.",
                ItemCategory.Weapon,
                ItemRarity.Rare,
                "twinblade",
                8,
                [new(ItemStatRules.Agility, 2), new(ItemStatRules.Speed, 2)],
                true
            ),
            new(
                9025,
                "boss-wraith",
                "Wraith pendant",
                "A pale crystal recovers scattered traces of magic.",
                ItemCategory.Amulet,
                ItemRarity.Rare,
                "amulet-amethyst",
                0,
                [new(ItemStatRules.Intelligence, 2), new(ItemStatRules.CritChance, 5)],
                true
            ),
            new(
                9026,
                "boss-requiem",
                "Requiem mace",
                "A bell tolls within the head of this weapon for every fallen enemy.",
                ItemCategory.Weapon,
                ItemRarity.Legendary,
                "mace",
                15,
                [
                    new(ItemStatRules.Attack, 4),
                    new(ItemStatRules.Defense, 4),
                    new(ItemStatRules.HealingReceived, 6),
                ],
                true
            ),
            new(
                9027,
                "boss-breakwater",
                "Breakwater shield",
                "The wardens of the drowned city answered every tide with steel.",
                ItemCategory.Shield,
                ItemRarity.Rare,
                "buckler",
                0,
                [
                    new(ItemStatRules.Defense, 6),
                    new(ItemStatRules.BlockChance, 18),
                    new(ItemStatRules.Agility, 2),
                ],
                true
            ),
            new(
                9028,
                "boss-tidecaller",
                "Tidecaller's mantle",
                "A woven coat that shelters companions under a crest of sea foam.",
                ItemCategory.Armor,
                ItemRarity.Epic,
                "traveler-garb",
                0,
                [
                    new(ItemStatRules.Defense, 6),
                    new(ItemStatRules.MagicResistance, 6),
                    new(ItemStatRules.MaxMana, 6),
                ],
                true
            ),
            new(
                9029,
                "boss-trident",
                "Trident of the Deep",
                "An abyssal spear that strikes with the rhythm of the tide. Occupies both hands.",
                ItemCategory.Spear,
                ItemRarity.Legendary,
                "hunting-spear",
                21,
                [
                    new(ItemStatRules.Attack, 5),
                    new(ItemStatRules.Agility, 3),
                    new(ItemStatRules.Penetration, 3),
                ],
                true
            ),
            new(
                9030,
                "boss-nightcurrent",
                "Nightcurrent amulet",
                "A pearl pulled from the black waters beneath the Tyrant's throne.",
                ItemCategory.Amulet,
                ItemRarity.Epic,
                "amulet-sapphire",
                0,
                [
                    new(ItemStatRules.Endurance, 2),
                    new(ItemStatRules.StatusResistance, 10),
                    new(ItemStatRules.Defense, 3),
                ],
                true
            ),
        ];
}
