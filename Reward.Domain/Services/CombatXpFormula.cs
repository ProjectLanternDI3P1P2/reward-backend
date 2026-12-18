namespace Reward.Domain.Services;

/// <summary>One uniform, inclusive draw for the entire winning combat.</summary>
public static class CombatXpFormula
{
    /// <summary>Version 2: a run started by a group earns 15 % less (ADR-GLOB-015).</summary>
    public const int Version = 2;

    /// <summary>Experience lost by every hero when the run was started by two or more.</summary>
    public const int GroupMalusPercent = 15;

    public static (long Minimum, long Maximum) Bounds(int dungeonLevel, int floor)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(dungeonLevel, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(floor, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(floor, 4);

        decimal d = dungeonLevel - 1;
        decimal mean = 100m * (1m + 0.20m * d + 0.02m * d * d);
        for (int i = 1; i < floor; i++)
        {
            mean *= 1.35m;
        }

        // Keep decimal precision through every floor and round only the two bounds.
        return (
            (long)decimal.Round(mean * 0.8m, MidpointRounding.AwayFromZero),
            (long)decimal.Round(mean * 1.2m, MidpointRounding.AwayFromZero)
        );
    }

    public static long Draw(int dungeonLevel, int floor, IRandomNumberGenerator random)
    {
        var (minimum, maximum) = Bounds(dungeonLevel, floor);
        return minimum + random.NextInt64(maximum - minimum + 1);
    }

    /// <summary>
    /// The draw once the group malus applies: 15 % off for a run started by two heroes or more,
    /// whoever is still standing, rounded down and never below one. A solo run keeps it whole.
    /// </summary>
    public static long ForParty(long amount, int partySize)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(amount);
        return partySize < 2 ? amount : Math.Max(1, amount * (100 - GroupMalusPercent) / 100);
    }
}
