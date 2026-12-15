using FluentAssertions;
using Moq;
using Reward.Domain.Services;

namespace Reward.Test.Domain.Services;

public sealed class CombatXpFormulaTests
{
    [Theory]
    [InlineData(1, 1, 80, 120)]
    [InlineData(1, 2, 108, 162)]
    [InlineData(1, 3, 146, 219)]
    [InlineData(1, 4, 197, 295)]
    [InlineData(5, 1, 170, 254)]
    [InlineData(5, 2, 229, 343)]
    [InlineData(5, 3, 309, 464)]
    [InlineData(5, 4, 417, 626)]
    [InlineData(6, 3, 365, 547)] // lower bound 364.5 rounds away from zero
    public void Draw_UsesBothInclusiveBounds(int level, int floor, long minimum, long maximum)
    {
        long width = maximum - minimum + 1;
        var random = new Mock<IRandomNumberGenerator>(MockBehavior.Strict);
        random.SetupSequence(x => x.NextInt64(width)).Returns(0).Returns(width - 1);

        CombatXpFormula.Draw(level, floor, random.Object).Should().Be(minimum);
        CombatXpFormula.Draw(level, floor, random.Object).Should().Be(maximum);
        random.Verify(x => x.NextInt64(width), Times.Exactly(2));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 0)]
    [InlineData(1, 5)]
    public void Bounds_RejectsInvalidContext(int level, int floor)
    {
        Action calculate = () => CombatXpFormula.Bounds(level, floor);
        calculate.Should().Throw<ArgumentOutOfRangeException>();
    }
}
