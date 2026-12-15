namespace Reward.Domain.Services;

/// <summary>One uniform, inclusive draw for the entire winning combat.</summary>
public static class CombatXpFormula
{
    public const int Version = 1;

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
}
