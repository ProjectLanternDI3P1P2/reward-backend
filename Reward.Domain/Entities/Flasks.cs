namespace Reward.Domain.Entities;

/// <summary>
/// The flasks a hero gets back at each dungeon entry: a few charges, never refilled between
/// floors. An empty flask stays in the bag until the next entry.
/// </summary>
public static class Flasks
{
    public static readonly Guid LifeFlaskId = Guid.Parse("cb000000-0000-4000-8000-000000000016");
    public static readonly Guid MoonlightFlaskId = Guid.Parse(
        "cb000000-0000-4000-8000-000000000017"
    );

    public static bool IsFlask(Guid itemId) => itemId == LifeFlaskId || itemId == MoonlightFlaskId;

    /// <summary>The charges of each flask for a class: a mage shares them between life and mana.</summary>
    public static IReadOnlyDictionary<Guid, int> ChargesFor(string classCode) =>
        string.Equals(classCode, "mage", StringComparison.OrdinalIgnoreCase)
            ? new Dictionary<Guid, int> { [LifeFlaskId] = 3, [MoonlightFlaskId] = 2 }
            : new Dictionary<Guid, int> { [LifeFlaskId] = 4 };
}
