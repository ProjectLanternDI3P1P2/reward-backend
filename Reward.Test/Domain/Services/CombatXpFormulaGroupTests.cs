using FluentAssertions;
using Reward.Domain.Services;

namespace Reward.Test.Domain.Services;

public sealed class CombatXpFormulaGroupTests
{
    [Theory]
    [InlineData(1, 100, 100)]
    [InlineData(0, 100, 100)]
    [InlineData(2, 100, 85)]
    [InlineData(4, 100, 85)]
    [InlineData(2, 457, 388)] // 388.45, rounded down
    [InlineData(2, 1, 1)] // never below one
    [InlineData(3, 2, 1)]
    public void ForParty_GroupRunLosesFifteenPercentRoundedDownNeverBelowOne(
        int partySize,
        long amount,
        long expected
    )
    {
        CombatXpFormula.ForParty(amount, partySize).Should().Be(expected);
    }

    [Fact]
    public void ForParty_ASurvivingSoloHeroOfAGroupRunStillPaysTheMalus()
    {
        // The size is the party the run started with, not the heroes still standing.
        CombatXpFormula.ForParty(200, partySize: 3).Should().Be(170);
    }
}
