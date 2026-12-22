using System.Diagnostics.Metrics;
using FluentAssertions;
using MediatR;
using Microsoft.Extensions.Diagnostics.Metrics.Testing;
using Moq;
using Reward.Application.Authorization;
using Reward.Application.Exceptions;
using Reward.Application.Features.InventoryUseCase.ConsumeConsumable;
using Reward.Application.Features.InventoryUseCase.EquipItem;
using Reward.Application.Features.InventoryUseCase.GetHeroInventory;
using Reward.Application.Observability;
using Reward.Application.Ports;
using Reward.Domain.Exceptions;
using Reward.Test.TestSupport;

namespace Reward.Test.Observability;

/// <summary>Each KPI of docs/kpi-reward.md is recorded with the right name, tags and value.</summary>
public sealed class RewardKpiTests
{
    private readonly RewardMetrics _metrics;
    private readonly IMeterFactory _meterFactory;

    public RewardKpiTests() => _metrics = TestMetrics.Create(out _meterFactory);

    [Fact]
    public async Task InventoryAction_Success_CountsOneSuccessAndRecordsItsDuration()
    {
        using var actions = Collect<long>("reward.inventory.actions");
        using var durations = Collect<double>("reward.inventory.action.duration");

        await RunInventory<Unit>(
            new EquipItemCommand(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid()),
            () => Unit.Value
        );

        var measurement = actions.GetMeasurementSnapshot().Should().ContainSingle().Subject;
        measurement.Value.Should().Be(1);
        measurement.Tags["action"].Should().Be("equip");
        measurement.Tags["outcome"].Should().Be("success");
        durations
            .GetMeasurementSnapshot()
            .Should()
            .ContainSingle()
            .Which.Value.Should()
            .BeGreaterThanOrEqualTo(0);
    }

    [Fact]
    public async Task InventoryAction_IdempotentReplay_IsCountedAsReplayedNotAsANewUse()
    {
        using var actions = Collect<long>("reward.inventory.actions");

        await RunInventory(
            new ConsumeConsumableCommand(Guid.NewGuid(), Guid.NewGuid(), "use-1", []),
            () => new ConsumeConsumableResult(Guid.NewGuid(), 2, AlreadyConsumed: true, [])
        );

        actions.GetMeasurementSnapshot().Single().Tags["outcome"].Should().Be("replayed");
    }

    [Theory]
    [MemberData(nameof(Refusals), DisableDiscoveryEnumeration = true)]
    public async Task InventoryAction_Failure_IsCountedWithItsCauseAndStillThrown(
        Exception failure,
        string expectedOutcome
    )
    {
        using var actions = Collect<long>("reward.inventory.actions");

        Func<Task> act = () =>
            RunInventory<Unit>(
                new EquipItemCommand(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid()),
                () => throw failure
            );

        await act.Should().ThrowAsync<Exception>().Where(thrown => thrown == failure);
        actions.GetMeasurementSnapshot().Single().Tags["outcome"].Should().Be(expectedOutcome);
    }

    public static TheoryData<Exception, string> Refusals() =>
        new()
        {
            { new InventoryCapacityExceededException("item", 40), "refused_capacity" },
            { new ItemNotEquippableException("level too low"), "refused_rule" },
            { new KeyNotFoundException("missing"), "not_found" },
            { new UnauthorizedException("no identity"), "unauthorized" },
            { new ExternalServiceUnavailableException("Player"), "dependency_unavailable" },
            { new InvalidOperationException("bug"), "error" },
        };

    [Fact]
    public async Task ReadOnlyRequest_IsNotAnInventoryActionKpi()
    {
        using var actions = Collect<long>("reward.inventory.actions");

        await RunInventory<HeroInventory?>(new GetHeroInventoryQuery(Guid.NewGuid()), () => null);

        actions.GetMeasurementSnapshot().Should().BeEmpty();
    }

    [Theory]
    [InlineData(null, "missing_identity")]
    [InlineData("intruder", "not_owner")]
    public async Task HeroAccessDenied_IsCountedByReason(string? userId, string expectedReason)
    {
        using var denied = Collect<long>("reward.security.hero_access.denied");
        var caller = new Mock<ICallerContext>();
        caller.SetupGet(context => context.IsPlayerRequest).Returns(true);
        caller.SetupGet(context => context.ExternalUserId).Returns(userId);
        var behavior = new HeroOwnershipBehavior<GetHeroInventoryQuery, Unit>(
            caller.Object,
            Mock.Of<IHeroProfileClient>(),
            new HeroAccessContext(),
            _metrics
        );

        Func<Task> act = () =>
            behavior.Handle(
                new GetHeroInventoryQuery(Guid.NewGuid()),
                _ => Task.FromResult(Unit.Value),
                TestContext.Current.CancellationToken
            );

        await act.Should().ThrowAsync<Exception>();
        denied.GetMeasurementSnapshot().Single().Tags["reason"].Should().Be(expectedReason);
    }

    [Fact]
    public void OutboxBacklog_IsObservableAsPendingCountAndOldestAge()
    {
        using var pending = Collect<long>("reward.outbox.pending");
        using var age = Collect<double>("reward.outbox.oldest_pending.age");

        _metrics.UpdateOutboxBacklog(42, TimeSpan.FromSeconds(90));
        pending.RecordObservableInstruments();
        age.RecordObservableInstruments();

        pending.LastMeasurement!.Value.Should().Be(42);
        age.LastMeasurement!.Value.Should().Be(90);
    }

    [Fact]
    public void OutboxPublication_SuccessAndFailure_AreCountedPerEventType()
    {
        using var published = Collect<long>("reward.outbox.published");
        using var failures = Collect<long>("reward.outbox.publish.failures");

        _metrics.RecordOutboxPublished("rewards.equipment-changed");
        _metrics.RecordOutboxPublishFailure("rewards.inventory-item-consumed");

        published.LastMeasurement!.Tags["event.type"].Should().Be("rewards.equipment-changed");
        failures.LastMeasurement!.Tags["event.type"].Should().Be("rewards.inventory-item-consumed");
    }

    [Fact]
    public void PlayerCall_RecordsDurationWithOperationAndOutcome()
    {
        using var calls = Collect<double>("reward.player.call.duration");

        _metrics.RecordPlayerCall("get_owned_hero", "success", TimeSpan.FromMilliseconds(30));

        var measurement = calls.LastMeasurement!;
        measurement.Value.Should().BeApproximately(0.03, 0.0001);
        measurement.Tags["operation"].Should().Be("get_owned_hero");
        measurement.Tags["outcome"].Should().Be("success");
    }

    private MetricCollector<T> Collect<T>(string instrument)
        where T : struct => new(_meterFactory, RewardMetrics.MeterName, instrument);

    private Task<TResponse> RunInventory<TResponse>(object request, Func<TResponse> handler) =>
        (Task<TResponse>)
            typeof(RewardKpiTests)
                .GetMethod(
                    nameof(RunTyped),
                    System.Reflection.BindingFlags.NonPublic
                        | System.Reflection.BindingFlags.Instance
                )!
                .MakeGenericMethod(request.GetType(), typeof(TResponse))
                .Invoke(this, [request, handler])!;

    private Task<TResponse> RunTyped<TRequest, TResponse>(TRequest request, Func<TResponse> handler)
        where TRequest : notnull =>
        new InventoryMetricsBehavior<TRequest, TResponse>(_metrics).Handle(
            request,
            _ => Task.FromResult(handler()),
            TestContext.Current.CancellationToken
        );
}
