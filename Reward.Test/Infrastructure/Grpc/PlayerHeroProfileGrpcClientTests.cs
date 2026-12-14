using FluentAssertions;
using Grpc.Core;
using Microsoft.Extensions.Options;
using Moq;
using Reward.Application.Exceptions;
using Reward.Application.Ports;
using Reward.Contracts.V1;
using Reward.Infrastructure.Grpc.Clients;
using Reward.Infrastructure.Grpc.Configuration;
using Reward.Test.TestSupport;

namespace Reward.Test.Infrastructure.Grpc;

public sealed class PlayerHeroProfileGrpcClientTests
{
    private readonly Guid _heroId = Guid.NewGuid();
    private readonly Mock<RewardPlayerService.RewardPlayerServiceClient> _grpcClient = new();

    [Fact]
    public async Task GetOwnedHeroAsync_Owner_ReturnsProfileForTheGivenUserAndHero()
    {
        GetOwnedHeroRequest? sent = null;
        CallOptions callOptions = default;
        _grpcClient
            .Setup(client =>
                client.GetOwnedHeroAsync(It.IsAny<GetOwnedHeroRequest>(), It.IsAny<CallOptions>())
            )
            .Callback<GetOwnedHeroRequest, CallOptions>(
                (request, options) =>
                {
                    sent = request;
                    callOptions = options;
                }
            )
            .Returns(
                Reply(
                    new GetOwnedHeroReply
                    {
                        IsOwner = true,
                        Level = 7,
                        ClassTags = { "WARRIOR" },
                    }
                )
            );

        HeroProfile? hero = await CreateClient()
            .GetOwnedHeroAsync("keycloak-user", _heroId, TestContext.Current.CancellationToken);

        hero.Should().NotBeNull();
        hero!.HeroId.Should().Be(_heroId);
        hero.Level.Should().Be(7);
        hero.ClassTags.Should().Contain("warrior", "class tags are compared case-insensitively");
        sent!.ExternalUserId.Should().Be("keycloak-user");
        sent.HeroId.Should().Be(_heroId.ToString());
        callOptions.Deadline.Should().NotBeNull().And.BeAfter(DateTime.UtcNow);
    }

    [Fact]
    public async Task GetOwnedHeroAsync_NotOwnerOrUnknown_ReturnsNull()
    {
        _grpcClient
            .Setup(client =>
                client.GetOwnedHeroAsync(It.IsAny<GetOwnedHeroRequest>(), It.IsAny<CallOptions>())
            )
            .Returns(Reply(new GetOwnedHeroReply { IsOwner = false }));

        HeroProfile? hero = await CreateClient()
            .GetOwnedHeroAsync("keycloak-user", _heroId, TestContext.Current.CancellationToken);

        hero.Should().BeNull();
    }

    [Theory]
    [InlineData(StatusCode.Unavailable)]
    [InlineData(StatusCode.DeadlineExceeded)]
    [InlineData(StatusCode.Unimplemented)]
    public async Task GetOwnedHeroAsync_PlayerCannotAnswer_ThrowsDependencyUnavailable(
        StatusCode statusCode
    )
    {
        // Unimplemented is what Reward gets until Player ships GetOwnedHero.
        _grpcClient
            .Setup(client =>
                client.GetOwnedHeroAsync(It.IsAny<GetOwnedHeroRequest>(), It.IsAny<CallOptions>())
            )
            .Throws(new RpcException(new Status(statusCode, "Player failed.")));

        Func<Task> act = () =>
            CreateClient()
                .GetOwnedHeroAsync("keycloak-user", _heroId, TestContext.Current.CancellationToken);

        // Ownership is never assumed when Player cannot confirm it.
        await act.Should().ThrowAsync<ExternalServiceUnavailableException>();
    }

    private PlayerHeroProfileGrpcClient CreateClient() =>
        new(
            _grpcClient.Object,
            Options.Create(new PlayerGrpcClientOptions { TimeoutSeconds = 5 }),
            TestMetrics.Create()
        );

    private static AsyncUnaryCall<T> Reply<T>(T response) =>
        new(
            Task.FromResult(response),
            Task.FromResult(new Metadata()),
            () => Status.DefaultSuccess,
            () => [],
            () => { }
        );
}
