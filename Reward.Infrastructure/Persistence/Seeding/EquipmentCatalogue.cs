using Reward.Domain.Enums;
using Reward.Domain.Services;

namespace Reward.Infrastructure.Persistence.Seeding;

/// <summary>Authored equipment. Numbers, codes and visual keys are permanent identities.</summary>
public static class EquipmentCatalogue
{
    public sealed record Definition(
        int Number,
        string Code,
        string Name,
        string Description,
        ItemCategory Category,
        ItemRarity Rarity,
        string VisualKey,
        int BaseDamage,
        IReadOnlyList<ItemStat> Stats,
        bool BossOnly = false
    )
    {
        public Guid Id => Guid.Parse($"ca710000-0000-4000-8000-{Number:D12}");
        public int LevelRequired => Rarity.ToLevelRequired();
    }

    public static IReadOnlyList<Definition> Items { get; } = Create();

    private static IReadOnlyList<Definition> Create()
    {
        var items = new List<Definition>();
        Add(
            1,
            "watch-sword",
            ItemCategory.Weapon,
            "sword",
            [
                "Practice sword",
                "Watchman's sword",
                "Sentinel's sword",
                "Oathkeeper's sword",
                "Sword of the Last Watch",
            ],
            "A balanced blade carried by the dungeon watch. A steady choice for an attacker.",
            r => [new(ItemStatRules.Attack, 2 * r)],
            r => 5 + 2 * r
        );
        Add(
            2,
            "scout-twinblade",
            ItemCategory.Weapon,
            "twinblade",
            [
                "Scout's twinblade",
                "Pathfinder's twinblade",
                "Windrunner's twinblade",
                "Duskstrider's twinblade",
                "Twinblade of the Unseen Path",
            ],
            "A light, forked blade. Trades striking power for speed.",
            r => [new(ItemStatRules.Attack, r), new(ItemStatRules.Speed, r)],
            r => 4 + 2 * r
        );
        Add(
            3,
            "delver-axe",
            ItemCategory.Weapon,
            "axe",
            [
                "Delver's axe",
                "Tunnel guard's axe",
                "Riftcleaver axe",
                "Deepwarden's axe",
                "Axe of the Broken Gate",
            ],
            "A heavy axe that rewards committed blows. Hits hard, but slows its wielder.",
            r => [new(ItemStatRules.Attack, 3 * r), new(ItemStatRules.Speed, -1)],
            r => 7 + 2 * r
        );
        Add(
            4,
            "warden-mace",
            ItemCategory.Weapon,
            "mace",
            [
                "Warden's mace",
                "Gatekeeper's mace",
                "Bulwark mace",
                "Sanctuary mace",
                "Mace of the Unbroken Vigil",
            ],
            "A compact mace with a protective guard. Supports both attack and defense.",
            r => [new(ItemStatRules.Attack, r), new(ItemStatRules.Defense, r)],
            r => 6 + 2 * r
        );
        Add(
            5,
            "acolyte-wand",
            ItemCategory.Weapon,
            "wand",
            [
                "Acolyte's wand",
                "Channeler's wand",
                "Starseer's wand",
                "Moonkeeper's wand",
                "Wand of the Waking Lantern",
            ],
            "A light focus for swift attacks. Its blows are modest, but it is quick to bring to bear.",
            r => [new(ItemStatRules.Attack, r), new(ItemStatRules.Speed, 2 * r)],
            r => 3 + r
        );
        Add(
            6,
            "scout-buckler",
            ItemCategory.Shield,
            "buckler",
            [
                "Scout's buckler",
                "Trailguard buckler",
                "Skirmisher's buckler",
                "Windward buckler",
                "Buckler of the First Light",
            ],
            "A light shield that protects without giving up a quick step.",
            r => [new(ItemStatRules.Defense, 2 * r), new(ItemStatRules.Speed, r)]
        );
        Add(
            7,
            "watch-shield",
            ItemCategory.Shield,
            "guard-shield",
            [
                "Watch shield",
                "Gate shield",
                "Sentinel's shield",
                "Citadel shield",
                "Shield of the Endless Watch",
            ],
            "A broad shield for holding the line. Strong protection at the cost of speed.",
            r => [new(ItemStatRules.Defense, 4 * r), new(ItemStatRules.Speed, -1)]
        );
        Add(
            8,
            "forester-tunic",
            ItemCategory.Armor,
            "forester-tunic",
            [
                "Forester's tunic",
                "Ranger's tunic",
                "Pathwarden tunic",
                "Duskwood tunic",
                "Tunic of the Hidden Trail",
            ],
            "A supple tunic for a moving fight. Favors speed over heavy protection.",
            r => [new(ItemStatRules.Defense, r), new(ItemStatRules.Speed, r)]
        );
        Add(
            9,
            "traveler-garb",
            ItemCategory.Armor,
            "traveler-garb",
            [
                "Traveler's garb",
                "Pilgrim's garb",
                "Waykeeper's garb",
                "Sanctum garb",
                "Garb of the Lantern Bearer",
            ],
            "Layered travel clothes stitched with protective charms. Strong defense, with a little less freedom to move.",
            r => [new(ItemStatRules.Defense, 3 * r), new(ItemStatRules.Speed, -1)]
        );
        Add(
            10,
            "swift-ring",
            ItemCategory.Ring,
            "ring",
            [
                "Ring of quick steps",
                "Ring of pursuit",
                "Ring of the swift hand",
                "Ring of the fleeting shadow",
                "Ring of the Uncaught Wind",
            ],
            "A narrow ring that steadies a quick hand. Raises attack and speed.",
            r => [new(ItemStatRules.Attack, r), new(ItemStatRules.Speed, r)]
        );
        Add(
            11,
            "vigor-ring",
            ItemCategory.Ring,
            "ring",
            [
                "Ring of resolve",
                "Ring of endurance",
                "Ring of the steadfast",
                "Ring of the iron will",
                "Ring of the Unyielding Heart",
            ],
            "A broad ring worn by those who hold their ground. Raises defense.",
            r => [new(ItemStatRules.Defense, 2 * r)]
        );
        Add(
            12,
            "channeler-amulet",
            ItemCategory.Amulet,
            "amulet",
            [
                "Apprentice's amulet",
                "Channeler's amulet",
                "Starseer's amulet",
                "Moonkeeper's amulet",
                "Amulet of the Boundless Night",
            ],
            "A focus worn close to the heart. Strengthens attacks and wards off incoming blows.",
            r => [new(ItemStatRules.Attack, 2 * r), new(ItemStatRules.Defense, r)]
        );
        Add(
            13,
            "guardian-amulet",
            ItemCategory.Amulet,
            "amulet",
            [
                "Guardian's amulet",
                "Protector's amulet",
                "Sanctuary amulet",
                "Citadel amulet",
                "Amulet of the Unbroken Promise",
            ],
            "A guardian's keepsake. Raises defense and keeps its bearer ready to move.",
            r => [new(ItemStatRules.Defense, 2 * r), new(ItemStatRules.Speed, r)]
        );

        Add(
            14,
            "trail-shortbow",
            ItemCategory.Bow,
            "shortbow",
            [
                "Trail shortbow",
                "Scout's shortbow",
                "Windrunner's shortbow",
                "Duskstrider's shortbow",
                "Shortbow of the Uncaught Wind",
            ],
            "A compact bow for a quick hand. Trades raw power for speed and occupies both hands.",
            r => [new(ItemStatRules.Attack, 2 * r), new(ItemStatRules.Speed, 2 * r)],
            r => 6 + 2 * r
        );
        Add(
            15,
            "watch-longbow",
            ItemCategory.Bow,
            "longbow",
            [
                "Watch longbow",
                "Sentry's longbow",
                "Highwarden's longbow",
                "Oathkeeper's longbow",
                "Longbow of the Last Watch",
            ],
            "A heavy bow made for powerful shots. Strong damage at the cost of speed; occupies both hands.",
            r => [new(ItemStatRules.Attack, 4 * r), new(ItemStatRules.Speed, -1)],
            r => 10 + 3 * r
        );
        Add(
            16,
            "hunter-recurve",
            ItemCategory.Bow,
            "recurve-bow",
            [
                "Hunter's recurve bow",
                "Pathfinder's recurve bow",
                "Deepwood recurve bow",
                "Moonkeeper's recurve bow",
                "Recurve Bow of the Hidden Trail",
            ],
            "A recurved hunting bow that balances striking power and speed. Occupies both hands.",
            r => [new(ItemStatRules.Attack, 3 * r), new(ItemStatRules.Speed, r)],
            r => 8 + 3 * r
        );
        Add(
            17,
            "hunter-spear",
            ItemCategory.Spear,
            "hunting-spear",
            [
                "Hunter's spear",
                "Trailguard spear",
                "Pathwarden spear",
                "Deepwarden's spear",
                "Spear of the First Light",
            ],
            "A hunting spear with a balanced shaft. Supports attack and defense without slowing its bearer; occupies both hands.",
            r =>
                [
                    new(ItemStatRules.Attack, 2 * r),
                    new(ItemStatRules.Defense, r),
                    new(ItemStatRules.Speed, r),
                ],
            r => 8 + 3 * r
        );
        Add(
            18,
            "sentinel-pike",
            ItemCategory.Spear,
            "sentinel-pike",
            [
                "Gate pike",
                "Sentinel's pike",
                "Citadel pike",
                "Sanctuary pike",
                "Pike of the Unbroken Vigil",
            ],
            "A braced pike for holding the line. Favors defense over speed and occupies both hands.",
            r =>
                [
                    new(ItemStatRules.Attack, 2 * r),
                    new(ItemStatRules.Defense, 3 * r),
                    new(ItemStatRules.Speed, -1),
                ],
            r => 10 + 3 * r
        );
        Add(
            19,
            "gate-halberd",
            ItemCategory.Halberd,
            "halberd",
            [
                "Gate halberd",
                "Gatekeeper's halberd",
                "Riftcleaver halberd",
                "Dreadwarden's halberd",
                "Halberd of the Broken Gate",
            ],
            "A weighty axe-bladed polearm. Delivers the hardest blows at a substantial speed cost; occupies both hands.",
            r => [new(ItemStatRules.Attack, 5 * r), new(ItemStatRules.Speed, -3)],
            r => 11 + 3 * r
        );

        items.AddRange([
            new(
                9001,
                "boss-last-veil",
                "Shield of the Last Veil",
                "Carried by the keeper at the final gate. A stubborn defense for a slower step.",
                ItemCategory.Shield,
                ItemRarity.Legendary,
                "ward-shield",
                0,
                [new(ItemStatRules.Defense, 23), new(ItemStatRules.Speed, -1)],
                true
            ),
            new(
                9002,
                "boss-rootbinder",
                "Rootbinder's mace",
                "A dungeon guardian's knotted mace. Its weight lends strength to both strike and stance.",
                ItemCategory.Weapon,
                ItemRarity.Epic,
                "mace",
                15,
                [
                    new(ItemStatRules.Attack, 6),
                    new(ItemStatRules.Defense, 6),
                    new(ItemStatRules.Speed, -1),
                ],
                true
            ),
            new(
                9003,
                "boss-moonwake",
                "Moonwake wand",
                "A pale focus taken from a fallen keeper. Light enough to follow the quickest hand.",
                ItemCategory.Weapon,
                ItemRarity.Epic,
                "wand",
                12,
                [new(ItemStatRules.Attack, 4), new(ItemStatRules.Speed, 5)],
                true
            ),
            new(
                9004,
                "boss-wayfarer",
                "Last Wayfarer's ring",
                "The last keepsake of a runner who reached the deep halls. Favors speed and survival.",
                ItemCategory.Ring,
                ItemRarity.Rare,
                "ring",
                0,
                [new(ItemStatRules.Speed, 4), new(ItemStatRules.Defense, 2)],
                true
            ),
            new(
                9005,
                "boss-lanternheart",
                "Lanternheart amulet",
                "A light recovered from the dungeon's oldest sentinel. Strengthens strike, guard and step alike.",
                ItemCategory.Amulet,
                ItemRarity.Legendary,
                "amulet",
                0,
                [
                    new(ItemStatRules.Attack, 5),
                    new(ItemStatRules.Defense, 5),
                    new(ItemStatRules.Speed, 2),
                ],
                true
            ),
        ]);
        items.AddRange([
            new(
                9006,
                "boss-stormbranch",
                "Stormbranch shortbow",
                "A storm-scarred keeper's bow. Its percentage speed bonus rewards an already swift build. Occupies both hands.",
                ItemCategory.Bow,
                ItemRarity.Epic,
                "shortbow",
                16,
                [
                    new(ItemStatRules.Attack, 8),
                    new(ItemStatRules.Speed, 3),
                    new(ItemStatRules.Speed, 20, ItemStatRules.PercentType),
                ],
                true
            ),
            new(
                9007,
                "boss-hollowwatch",
                "Hollowwatch longbow",
                "The deep sentry's heavy bow. Amplifies attack rather than granting a large flat bonus, at the cost of speed. Occupies both hands.",
                ItemCategory.Bow,
                ItemRarity.Legendary,
                "longbow",
                28,
                [
                    new(ItemStatRules.Attack, 10),
                    new(ItemStatRules.Attack, 20, ItemStatRules.PercentType),
                    new(ItemStatRules.Speed, -2),
                ],
                true
            ),
            new(
                9008,
                "boss-verdant-vigil",
                "Recurve Bow of the Verdant Vigil",
                "A guardian's hunting bow. Trades some striking power for a ward that scales with its bearer's defense. Occupies both hands.",
                ItemCategory.Bow,
                ItemRarity.Rare,
                "recurve-bow",
                16,
                [
                    new(ItemStatRules.Attack, 5),
                    new(ItemStatRules.Speed, 2),
                    new(ItemStatRules.Defense, 20, ItemStatRules.PercentType),
                ],
                true
            ),
            new(
                9009,
                "boss-deepwarden-spear",
                "Deepwarden's oath-spear",
                "A spear recovered from a fallen warden. Its protective magic rewards a defensive build. Occupies both hands.",
                ItemCategory.Spear,
                ItemRarity.Epic,
                "hunting-spear",
                22,
                [
                    new(ItemStatRules.Attack, 10),
                    new(ItemStatRules.Defense, 25, ItemStatRules.PercentType),
                ],
                true
            ),
            new(
                9010,
                "boss-last-gate-pike",
                "Pike of the Last Gate",
                "A final guardian's pike. Sacrifices attack and speed for both flat and scaling defense. Occupies both hands.",
                ItemCategory.Spear,
                ItemRarity.Legendary,
                "sentinel-pike",
                25,
                [
                    new(ItemStatRules.Attack, 5),
                    new(ItemStatRules.Defense, 12),
                    new(ItemStatRules.Defense, 25, ItemStatRules.PercentType),
                    new(ItemStatRules.Speed, -2),
                ],
                true
            ),
            new(
                9011,
                "boss-riftlord-halberd",
                "Riftlord's halberd",
                "A dungeon lord's ponderous polearm. Its attack multiplier favors a powerful bearer, with a steep speed penalty. Occupies both hands.",
                ItemCategory.Halberd,
                ItemRarity.Legendary,
                "halberd",
                28,
                [
                    new(ItemStatRules.Attack, 15),
                    new(ItemStatRules.Attack, 20, ItemStatRules.PercentType),
                    new(ItemStatRules.Speed, -4),
                ],
                true
            ),
        ]);
        return items.AsReadOnly();

        void Add(
            int number,
            string code,
            ItemCategory category,
            string visualKey,
            string[] names,
            string description,
            Func<int, IReadOnlyList<ItemStat>> stats,
            Func<int, int>? damage = null
        )
        {
            ItemRarity[] rarities =
            [
                ItemRarity.Common,
                ItemRarity.Uncommon,
                ItemRarity.Rare,
                ItemRarity.Epic,
                ItemRarity.Legendary,
            ];
            for (int index = 0; index < rarities.Length; index++)
            {
                int rank = index + 1;
                items.Add(
                    new(
                        number * 100 + rank,
                        $"{code}-{rank}",
                        names[index],
                        description,
                        category,
                        rarities[index],
                        visualKey,
                        damage?.Invoke(rank) ?? 0,
                        stats(rank)
                    )
                );
            }
        }
    }
}
