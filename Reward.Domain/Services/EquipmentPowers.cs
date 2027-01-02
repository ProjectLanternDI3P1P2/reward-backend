namespace Reward.Domain.Services;

/// <summary>Fixed per catalogue identity. A two-handed item or duplicate jewel supplies one power.</summary>
public sealed record PowerSpec(
    string CatalogueCode,
    string Name,
    string Description,
    string Trigger,
    string Operation,
    int Amount,
    int Threshold = 1,
    int CooldownRounds = 0,
    int ChancePercent = 100,
    int Duration = 0,
    int MaxStacks = 1
);

public static class EquipmentPowers
{
    public static PowerSpec? For(string? code) =>
        code is null ? null : ByCode.GetValueOrDefault(code);

    private static readonly IReadOnlyDictionary<string, PowerSpec> ByCode = new PowerSpec[]
    {
        // Ordinary equipment. Small, conditional benefits leave a role for lower-tier pieces.
        new(
            "watch-sword-5",
            "Measured blow",
            "Every third basic attack gains 12% damage.",
            "Attack",
            "AttackDamage",
            12,
            Threshold: 3
        ),
        new(
            "scout-twinblade-4",
            "Feint",
            "Dodging adds 6 points of critical chance to your next offensive action.",
            "Dodge",
            "NextCritical",
            6
        ),
        new(
            "warden-mace-5",
            "Entrench",
            "Guarding grants a barrier worth 3% of max HP, once every 3 rounds.",
            "Defend",
            "Barrier",
            3,
            CooldownRounds: 3
        ),
        new(
            "acolyte-wand-5",
            "Kindle",
            "Every fourth damaging spell gains 15% damage.",
            "SpellCast",
            "SpellDamage",
            15,
            Threshold: 4
        ),
        new(
            "watch-shield-4",
            "Brace",
            "Every 3 blocks grant a barrier worth 4% of max HP.",
            "Block",
            "Barrier",
            4,
            Threshold: 3
        ),
        new(
            "forester-tunic-5",
            "Leaf cover",
            "Start each fight with a barrier worth 4% of max HP.",
            "CombatStart",
            "Barrier",
            4
        ),
        new(
            "channeler-amulet-4",
            "Flow",
            "Every 10 mana spent restores 1 mana during the first 6 rounds.",
            "ManaSpent",
            "RestoreMana",
            1,
            Threshold: 10
        ),
        new(
            "trail-shortbow-5",
            "Split arrow",
            "A critical hit deals 12% of the HP lost to a second enemy, once per action.",
            "Critical",
            "Ricochet",
            12
        ),
        new(
            "hunter-spear-4",
            "Pin",
            "Hits have a 15% chance to weaken the target for 2 turns, once per action.",
            "Hit",
            "Weaken",
            10,
            ChancePercent: 15
        ),
        new(
            "vigor-ring-5",
            "Second wind",
            "Once per fight below 30% HP, gain a barrier worth 5% of max HP.",
            "LowHp",
            "Barrier",
            5
        ),
        new(
            "boss-last-veil",
            "Last veil",
            "Every 3 blocks grant a barrier worth 12% of max HP.",
            "Block",
            "Barrier",
            12,
            Threshold: 3
        ),
        new(
            "boss-rootbinder",
            "Deep roots",
            "Excess life steal becomes a barrier up to 10% of max HP, once per action.",
            "LifeSteal",
            "OverhealBarrier",
            10
        ),
        new(
            "boss-moonwake",
            "Lunar tide",
            "Every third damaging spell gains 35% damage on all targets.",
            "SpellCast",
            "SpellDamage",
            35,
            Threshold: 3
        ),
        new(
            "boss-wayfarer",
            "Sidestep",
            "Dodging adds 20 points of critical chance to your next offensive action.",
            "Dodge",
            "NextCritical",
            20
        ),
        new(
            "boss-lanternheart",
            "Dying light",
            "Below 30% HP, triple equipment HP regeneration during the first 6 rounds.",
            "LowHp",
            "Regeneration",
            200
        ),
        new(
            "boss-stormbranch",
            "Forked lightning",
            "A critical hit deals 30% of the HP lost to a second enemy, once per action.",
            "Critical",
            "Ricochet",
            30
        ),
        new(
            "boss-hollowwatch",
            "Stillness",
            "Start a turn unharmed since your last turn to gain 25 points of critical chance on your next offensive action.",
            "TurnStart",
            "UnhurtCritical",
            25
        ),
        new(
            "boss-verdant-vigil",
            "Green refuge",
            "Dodging heals 4% of max HP, once per round for the first 6 rounds.",
            "Dodge",
            "RecoverHealth",
            4,
            CooldownRounds: 1
        ),
        new(
            "boss-deepwarden-spear",
            "Oathbound",
            "Add 25% of defense to physical attack, up to 12.",
            "Passive",
            "DefenseToAttack",
            25
        ),
        new(
            "boss-last-gate-pike",
            "Hold the line",
            "Losing HP to a hit grants 5% base defense for the fight, stacking up to 4 times.",
            "DamageTaken",
            "Fortify",
            5,
            MaxStacks: 4
        ),
        new(
            "boss-riftlord-halberd",
            "Rift shock",
            "A killing blow deals 20% of attack to all remaining enemies, once per action.",
            "Kill",
            "Shockwave",
            20
        ),
        new(
            "boss-emberheart",
            "Last ember",
            "Survive lethal damage at 1 HP once per dungeon, even if you change amulets.",
            "FatalDamage",
            "LastStand",
            1
        ),
        new(
            "boss-crown-thorns",
            "Barbed crown",
            "Thorns can critically strike using your critical chance and damage.",
            "Thorns",
            "ThornCritical",
            1
        ),
        new(
            "boss-soulreaver",
            "Harvest",
            "A killing blow grants 5 Strength for your next 2 turns. Further kills refresh it.",
            "Kill",
            "Strength",
            5,
            Duration: 2
        ),
        new(
            "boss-singularity",
            "Collapse",
            "Every 15 mana spent deals 30% of magic power to all enemies, once per action.",
            "ManaSpent",
            "Explosion",
            30,
            Threshold: 15
        ),
        new(
            "boss-bastion",
            "Ash renewal",
            "Blocking heals 3% of max HP, once per round for the first 6 rounds.",
            "Block",
            "RecoverHealth",
            3,
            CooldownRounds: 1
        ),
        new(
            "boss-bloodpact",
            "Red bargain",
            "Above 30% HP, pay 2% of max HP for 12% more basic attack damage. Cannot kill you.",
            "Attack",
            "BloodPrice",
            12
        ),
        new(
            "boss-eclipse",
            "Waxing moon",
            "Basic attacks gain 12% damage while you have at least half your mana.",
            "Attack",
            "HighMana",
            12
        ),
        new(
            "boss-titan",
            "Stone sinew",
            "Add 25% of Endurance to physical attack, up to 10.",
            "Passive",
            "EnduranceToAttack",
            25
        ),
        new(
            "boss-cinderblade",
            "Hot steel",
            "Below half HP, basic attacks gain 18% damage.",
            "Attack",
            "WoundedDamage",
            18
        ),
        new(
            "boss-slagplate",
            "Molten shell",
            "When hit for HP damage, return 20% of defense to the attacker once every 2 rounds.",
            "DamageTaken",
            "Retaliate",
            20,
            CooldownRounds: 2
        ),
        new(
            "boss-caldera",
            "Seal the breach",
            "Once per fight below 30% HP, gain a barrier worth 12% of max HP.",
            "LowHp",
            "Barrier",
            12
        ),
        new(
            "boss-votive",
            "Sanctuary",
            "When a potion or healing skill restores HP, shield the recipient for 5% of their max HP.",
            "Heal",
            "AllyBarrier",
            5
        ),
        new(
            "boss-dirge",
            "Sapping cut",
            "Hits have a 40% chance to reduce enemy attack by 10% for 2 turns. Once per action.",
            "Hit",
            "Weaken",
            10,
            ChancePercent: 40
        ),
        new(
            "boss-wraith",
            "Soul spark",
            "A critical hit restores 2 mana once per round during the first 6 rounds.",
            "Critical",
            "RestoreMana",
            2,
            CooldownRounds: 1
        ),
        new(
            "boss-requiem",
            "Requiem",
            "A killing blow heals all standing allies for 3% of their max HP, once per action.",
            "Kill",
            "HealParty",
            3
        ),
        new(
            "boss-breakwater",
            "Rising tide",
            "Every 2 blocks add 25 points of critical chance to your next offensive action.",
            "Block",
            "NextCritical",
            25,
            Threshold: 2
        ),
        new(
            "boss-tidecaller",
            "Foam mantle",
            "Start each fight with a barrier worth 4% of max HP on each ally. Does not stack with itself.",
            "CombatStart",
            "WardParty",
            4
        ),
        new(
            "boss-trident",
            "Third wave",
            "Every third basic attack gains 30% damage.",
            "Attack",
            "AttackDamage",
            30,
            Threshold: 3
        ),
        new(
            "boss-nightcurrent",
            "Undertow",
            "Every third played turn in the first 6 rounds grants a barrier worth 6% of max HP.",
            "TurnEnd",
            "Barrier",
            6,
            Threshold: 3
        ),
    }.ToDictionary(p => p.CatalogueCode, StringComparer.Ordinal);
}
