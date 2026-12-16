using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Reward.Application.Ports;
using Reward.Infrastructure.Services;

namespace Reward.Test.Infrastructure.Services;

public sealed class MockHeroProfileClientTests
{
    private readonly MockHeroProfileClient _client = new(
        NullLogger<MockHeroProfileClient>.Instance
    );

    [Theory]
    [InlineData("11111111-1111-1111-1111-111111111111", 3, "WARRIOR")]
    [InlineData("22222222-2222-2222-2222-222222222222", 3, "MAGE")]
    [InlineData("33333333-3333-3333-3333-333333333333", 2, "ROGUE")]
    public async Task GetOwnedHero_SeededHero_ReturnsItsProfile(
        string heroId,
        int expectedLevel,
        string expectedClass
    )
    {
        HeroProfile? hero = await _client.GetOwnedHeroAsync(
            "any-user",
            Guid.Parse(heroId),
            TestContext.Current.CancellationToken
        );

        hero.Should().NotBeNull();
        hero!.HeroId.Should().Be(heroId);
        hero.Level.Should().Be(expectedLevel);
        hero.ClassTags.Should().Equal(expectedClass);
    }

    [Fact]
    public async Task GetOwnedHero_UnknownHero_ReturnsNothing()
    {
        HeroProfile? hero = await _client.GetOwnedHeroAsync(
            "any-user",
            Guid.NewGuid(),
            TestContext.Current.CancellationToken
        );

        hero.Should().BeNull();
    }
}
