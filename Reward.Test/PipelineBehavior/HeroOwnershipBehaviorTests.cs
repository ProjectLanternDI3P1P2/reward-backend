using FluentAssertions;
using MediatR;
using Moq;
using Reward.Application.Authorization;
using Reward.Application.Exceptions;
using Reward.Application.Features.InventoryUseCase.GetHeroInventory;
using Reward.Application.Features.InventoryUseCase.UnequipItem;
using Reward.Application.Observability;
using Reward.Application.Ports;
using Reward.Domain.Exceptions;
using Reward.Test.TestSupport;

namespace Reward.Test.PipelineBehavior;

/// <summary>Object-level authorization of hero data: a player only reaches their own heroes.</summary>
public sealed class HeroOwnershipBehaviorTests
{
    private const string Owner = "keycloak-owner";
    private const string Intruder = "keycloak-intruder";

    private readonly Guid _heroId = Guid.NewGuid();
    private readonly Mock<IHeroProfileClient> _profiles = new();
    private readonly HeroAccessContext _heroAccess = new();
    private readonly RewardMetrics _metrics = TestMetrics.Create();
    private bool _handlerCalled;

    public HeroOwnershipBehaviorTests()
    {
        _profiles
            .Setup(client =>
                client.GetOwnedHeroAsync(Owner, _heroId, It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(new HeroProfile(_heroId, 5, new HashSet<string> { "WARRIOR" }));
        _profiles
            .Setup(client =>
                client.GetOwnedHeroAsync(Intruder, _heroId, It.IsAny<CancellationToken>())
            )
            .ReturnsAsync((HeroProfile?)null);
    }

    [Fact]
    public async Task Owner_ReachesTheHandlerWithTheVerifiedHero()
    {
        await Run(new GetHeroInventoryQuery(_heroId), Player(Owner));

        _handlerCalled.Should().BeTrue();
        _heroAccess.VerifiedHero!.HeroId.Should().Be(_heroId);
        _heroAccess.VerifiedHero.Level.Should().Be(5);
    }

    [Fact]
    public async Task AnotherPlayer_GetsNotFoundAndTheHandlerNeverRuns()
    {
        Func<Task> act = () =>
            Run(new UnequipItemCommand(_heroId, Guid.NewGuid()), Player(Intruder));

        // 404, exactly as for an unknown hero: the existence of the hero is not disclosed.
        await act.Should().ThrowAsync<KeyNotFoundException>();
        _handlerCalled.Should().BeFalse();
        _heroAccess.VerifiedHero.Should().BeNull();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task PlayerRequestWithoutIdentity_IsUnauthorized(string? userId)
    {
        Func<Task> act = () => Run(new GetHeroInventoryQuery(_heroId), Player(userId));

        await act.Should().ThrowAsync<UnauthorizedException>();
        _handlerCalled.Should().BeFalse();
        _profiles.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task PlayerUnavailable_RefusesInsteadOfGrantingByDefault()
    {
        _profiles
            .Setup(client =>
                client.GetOwnedHeroAsync(Owner, _heroId, It.IsAny<CancellationToken>())
            )
            .ThrowsAsync(new ExternalServiceUnavailableException("Player"));

        Func<Task> act = () => Run(new GetHeroInventoryQuery(_heroId), Player(Owner));

        await act.Should().ThrowAsync<ExternalServiceUnavailableException>();
        _handlerCalled.Should().BeFalse();
    }

    [Fact]
    public async Task InternalServiceCall_IsNotAPlayerRequestAndIsNotChecked()
    {
        var internalCall = new Mock<ICallerContext>();
        internalCall.SetupGet(caller => caller.IsPlayerRequest).Returns(false);

        await Run(new GetHeroInventoryQuery(_heroId), internalCall.Object);

        _handlerCalled.Should().BeTrue();
        _profiles.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task RequestNotScopedToAHero_IsNotChecked()
    {
        var behavior = new HeroOwnershipBehavior<NotHeroScoped, Unit>(
            Player(null),
            _profiles.Object,
            _heroAccess,
            _metrics
        );

        await behavior.Handle(
            new NotHeroScoped(),
            _ =>
            {
                _handlerCalled = true;
                return Task.FromResult(Unit.Value);
            },
            TestContext.Current.CancellationToken
        );

        _handlerCalled.Should().BeTrue();
    }

    private async Task Run<TRequest>(TRequest request, ICallerContext caller)
        where TRequest : notnull
    {
        var behavior = new HeroOwnershipBehavior<TRequest, Unit>(
            caller,
            _profiles.Object,
            _heroAccess,
            _metrics
        );
        await behavior.Handle(
            request,
            _ =>
            {
                _handlerCalled = true;
                return Task.FromResult(Unit.Value);
            },
            TestContext.Current.CancellationToken
        );
    }

    private static ICallerContext Player(string? userId)
    {
        var caller = new Mock<ICallerContext>();
        caller.SetupGet(context => context.IsPlayerRequest).Returns(true);
        caller.SetupGet(context => context.ExternalUserId).Returns(userId);
        return caller.Object;
    }

    private sealed record NotHeroScoped;
}
