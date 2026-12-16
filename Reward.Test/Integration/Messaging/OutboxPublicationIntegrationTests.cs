using System.Diagnostics.Metrics;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.Metrics.Testing;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Reward.Application.Messaging;
using Reward.Application.Observability;
using Reward.Domain.Entities;
using Reward.Domain.Services;
using Reward.Infrastructure.Messaging;
using Reward.Infrastructure.Persistence;
using Reward.Test.TestSupport;

namespace Reward.Test.Integration.Messaging;

public sealed class OutboxPublicationIntegrationTests
    : IClassFixture<OutboxPublicationFixture>,
        IAsyncLifetime
{
    private const string EventType = "rewards.equipment-changed";
    private static readonly DateTimeOffset Now = new(2026, 12, 16, 12, 0, 0, TimeSpan.Zero);

    private readonly OutboxPublicationFixture _fixture;
    private readonly Mock<IMessagePublisher> _publisher = new();
    private readonly RewardMetrics _metrics;
    private readonly IMeterFactory _meterFactory;

    public OutboxPublicationIntegrationTests(OutboxPublicationFixture fixture)
    {
        _fixture = fixture;
        _metrics = TestMetrics.Create(out _meterFactory);
    }

    public ValueTask InitializeAsync() => new(_fixture.ResetAsync());

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task DispatchNext_PendingMessage_PublishesItOnceAndMarksIt()
    {
        OutboxMessage pending = await EnqueueAsync(Now.AddMinutes(-1));
        using var published = Collect<long>("reward.outbox.published");

        bool first = await DispatchNextAsync();
        bool second = await DispatchNextAsync();

        first.Should().BeTrue();
        second.Should().BeFalse("the only message is already published");
        _publisher.Verify(
            publisher =>
                publisher.PublishAsync(
                    It.Is<MessageEnvelope>(envelope =>
                        envelope.MessageId == pending.Id
                        && envelope.Type == EventType
                        && envelope.Payload.ToArray().SequenceEqual(pending.Payload)
                    ),
                    It.IsAny<CancellationToken>()
                ),
            Times.Once
        );
        OutboxMessage stored = await GetMessageAsync(pending.Id);
        stored.PublishedAtUtc.Should().Be(Now);
        stored.Attempts.Should().Be(1);
        published.LastMeasurement!.Tags["event.type"].Should().Be(EventType);
    }

    [Fact]
    public async Task DispatchNext_BrokerFailure_KeepsTheMessagePendingWithItsError()
    {
        OutboxMessage pending = await EnqueueAsync(Now.AddMinutes(-1));
        _publisher
            .Setup(publisher =>
                publisher.PublishAsync(It.IsAny<MessageEnvelope>(), It.IsAny<CancellationToken>())
            )
            .ThrowsAsync(new InvalidOperationException(new string('x', 2500)));
        using var failures = Collect<long>("reward.outbox.publish.failures");

        Func<Task> act = DispatchNextAsync;

        await act.Should().ThrowAsync<InvalidOperationException>();
        OutboxMessage stored = await GetMessageAsync(pending.Id);
        stored.PublishedAtUtc.Should().BeNull();
        stored.Attempts.Should().Be(1);
        stored.LastError.Should().HaveLength(2000);
        failures.LastMeasurement!.Tags["event.type"].Should().Be(EventType);
    }

    [Fact]
    public async Task RefreshBacklog_CountsPendingMessagesAndTheAgeOfTheOldest()
    {
        await EnqueueAsync(Now.AddSeconds(-90));
        await EnqueueAsync(Now.AddSeconds(-10));
        await EnqueueAsync(Now.AddHours(-1), publishedAt: Now);
        using var pending = Collect<long>("reward.outbox.pending");
        using var age = Collect<double>("reward.outbox.oldest_pending.age");

        await using RewardDbContext context = _fixture.CreateDbContext();
        await CreateDispatcher(context).RefreshBacklogAsync(TestContext.Current.CancellationToken);
        pending.RecordObservableInstruments();
        age.RecordObservableInstruments();

        pending.LastMeasurement!.Value.Should().Be(2);
        age.LastMeasurement!.Value.Should().Be(90);
    }

    [Fact]
    public async Task Worker_AfterABrokerFailure_RetriesUntilEveryMessageIsPublished()
    {
        OutboxMessage[] messages =
        [
            await EnqueueAsync(Now.AddMinutes(-2)),
            await EnqueueAsync(Now.AddMinutes(-1)),
        ];
        var allPublished = new TaskCompletionSource();
        int calls = 0;
        _publisher
            .Setup(publisher =>
                publisher.PublishAsync(It.IsAny<MessageEnvelope>(), It.IsAny<CancellationToken>())
            )
            .Returns(() =>
            {
                calls++;
                if (calls == 1)
                {
                    throw new InvalidOperationException("broker down");
                }

                if (calls == messages.Length + 1)
                {
                    allPublished.SetResult();
                }

                return Task.CompletedTask;
            });
        await using ServiceProvider services = new ServiceCollection()
            .AddScoped(_ => _fixture.CreateDbContext())
            .AddScoped(provider => CreateDispatcher(provider.GetRequiredService<RewardDbContext>()))
            .BuildServiceProvider();
        using var worker = new OutboxPublisherWorker(
            services.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<OutboxPublisherWorker>.Instance
        );

        await worker.StartAsync(TestContext.Current.CancellationToken);
        await allPublished.Task.WaitAsync(
            TimeSpan.FromSeconds(30),
            TestContext.Current.CancellationToken
        );
        // The last row is marked just after the publisher returns.
        await WaitUntilNothingIsPendingAsync();
        await worker.StopAsync(TestContext.Current.CancellationToken);

        (await GetMessageAsync(messages[0].Id)).LastError.Should().BeNull();
        calls.Should().Be(3, "one failure, then each message exactly once");
    }

    private async Task WaitUntilNothingIsPendingAsync()
    {
        for (int attempt = 0; attempt < 50; attempt++)
        {
            await using RewardDbContext context = _fixture.CreateDbContext();
            bool pending = await context.OutboxMessages.AnyAsync(
                message => message.PublishedAtUtc == null,
                TestContext.Current.CancellationToken
            );
            if (!pending)
            {
                return;
            }

            await Task.Delay(100, TestContext.Current.CancellationToken);
        }

        Assert.Fail("A message is still pending.");
    }

    private async Task<bool> DispatchNextAsync()
    {
        await using RewardDbContext context = _fixture.CreateDbContext();
        return await CreateDispatcher(context)
            .DispatchNextAsync(TestContext.Current.CancellationToken);
    }

    private OutboxDispatcher CreateDispatcher(RewardDbContext context) =>
        new(context, _publisher.Object, new FixedClock(), _metrics);

    private async Task<OutboxMessage> EnqueueAsync(
        DateTimeOffset occurredAt,
        DateTimeOffset? publishedAt = null
    )
    {
        var message = new OutboxMessage
        {
            Id = Guid.NewGuid(),
            CorrelationId = Guid.NewGuid().ToString(),
            Type = EventType,
            Version = 1,
            OccurredAtUtc = occurredAt,
            Producer = "reward",
            Payload = [1, 2, 3],
            PublishedAtUtc = publishedAt,
        };
        await using RewardDbContext context = _fixture.CreateDbContext();
        context.OutboxMessages.Add(message);
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        return message;
    }

    private async Task<OutboxMessage> GetMessageAsync(Guid id)
    {
        await using RewardDbContext context = _fixture.CreateDbContext();
        return await context
            .OutboxMessages.AsNoTracking()
            .SingleAsync(message => message.Id == id, TestContext.Current.CancellationToken);
    }

    private MetricCollector<T> Collect<T>(string instrument)
        where T : struct => new(_meterFactory, RewardMetrics.MeterName, instrument);

    private sealed class FixedClock : IClock
    {
        public DateTimeOffset UtcNow => Now;
    }
}
