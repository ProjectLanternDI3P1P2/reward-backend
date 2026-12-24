using Google.Protobuf;
using Google.Protobuf.WellKnownTypes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using Reward.Domain.Exceptions;
using Reward.Domain.Services;
using Reward.Infrastructure.Evidence.Wire;
using Reward.Infrastructure.Messaging;
using Reward.Infrastructure.Persistence;

namespace Reward.Infrastructure.Evidence;

/// <summary>Separate channels so unroutable inventory facts never block the receipt of run endings.</summary>
public sealed class InventoryEvidenceWorker(
    IServiceScopeFactory scopes,
    IOptions<RabbitMqOptions> options,
    IClock clock,
    ILogger<InventoryEvidenceWorker> logger
) : BackgroundService
{
    private readonly RabbitMqOptions settings = options.Value;
    public const string RoutingKey = "rewards.evidence-batch.v1";
    public const string ClosureKey = "dungeon.dungeon-run-ended.v1";

    protected override Task ExecuteAsync(CancellationToken token) =>
        Task.WhenAll(
            settings.PublishInventoryFacts
                ? ConnectAsync((channel, ct) => PublishAsync(channel, false, ct), token)
                : Task.CompletedTask,
            settings.PublishContextFacts
                ? ConnectAsync((channel, ct) => PublishAsync(channel, true, ct), token)
                : Task.CompletedTask,
            settings.ConsumeRunClosures ? ConnectAsync(SubscribeAsync, token) : Task.CompletedTask
        );

    private async Task ConnectAsync(
        Func<IChannel, CancellationToken, Task> run,
        CancellationToken token
    )
    {
        var factory = new ConnectionFactory
        {
            HostName = settings.HostName,
            Port = settings.Port,
            VirtualHost = settings.VirtualHost,
            UserName = settings.UserName,
            Password = settings.Password,
            AutomaticRecoveryEnabled = false,
        };
        while (!token.IsCancellationRequested)
        {
            try
            {
                await using var connection = await factory.CreateConnectionAsync(token);
                await using var channel = await connection.CreateChannelAsync(
                    new CreateChannelOptions(true, true),
                    token
                );
                await run(channel, token);
            }
            catch (Exception e) when (!token.IsCancellationRequested)
            {
                logger.LogWarning(e, "Reward evidence delivery interrupted, retrying");
                await Task.Delay(TimeSpan.FromSeconds(5), token);
            }
        }
    }

    private const string PendingInventory = """
        SELECT id AS "Id",transaction_id AS "Transaction",run_id AS "ScopeId",hero_id AS "Hero",player_id AS "Player",
               occurred_at AS "At",body::text AS "Body",kind AS "Kind" FROM inventory_evidence WHERE published_at IS NULL
        ORDER BY attempts,occurred_at,id FOR UPDATE SKIP LOCKED LIMIT 1
        """;

    private const string PendingContext = """
        SELECT id AS "Id",transaction_id AS "Transaction",correlation_id AS "ScopeId",NULL::uuid AS "Hero",NULL::uuid AS "Player",
               occurred_at AS "At",body::text AS "Body",kind AS "Kind" FROM reward_context_evidence WHERE published_at IS NULL
        ORDER BY attempts,occurred_at,id FOR UPDATE SKIP LOCKED LIMIT 1
        """;

    private sealed record Pending(
        Guid Id,
        Guid Transaction,
        Guid ScopeId,
        Guid? Hero,
        Guid? Player,
        DateTimeOffset At,
        string Body,
        string Kind
    )
    {
        public GameEventEnvelope Envelope()
        {
            var envelope = new GameEventEnvelope
            {
                EnvelopeVersion = 1,
                MessageId = Id.ToString(),
                TransactionId = Transaction.ToString(),
                ProducerSquad = 4,
                EventVersion = 1,
                OccurredAt = Timestamp.FromDateTimeOffset(At),
            };
            if (Hero is { } hero && Player is { } player)
            {
                envelope.EventType = "rewards.evidence-batch";
                envelope.EvidenceBatch = new EvidenceBatch
                {
                    RunId = ScopeId.ToString(),
                    HeroId = hero.ToString(),
                    PlayerId = player.ToString(),
                    RecordsJson = "[" + Body + "]",
                };
            }
            else
            {
                envelope.EventType = Kind switch
                {
                    "R09" => "rewards.item-catalog-published",
                    "R11" => "rewards.wallet-entry-posted",
                    _ => throw new InvalidOperationException("Unsupported reward context"),
                };
                envelope.CorrelationId = ScopeId.ToString();
                envelope.ContextRecord = new ContextRecord { RecordJson = Body };
            }
            return envelope;
        }
    }

    private async Task PublishAsync(IChannel channel, bool context, CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            if (!await PublishOneAsync(channel, context, token))
                await Task.Delay(TimeSpan.FromMilliseconds(500), token);
        }
    }

    private async Task<bool> PublishOneAsync(
        IChannel channel,
        bool context,
        CancellationToken token
    )
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<RewardDbContext>();
        await using var tx = await db.Database.BeginTransactionAsync(token);
        var row = await db
            .Database.SqlQueryRaw<Pending>(context ? PendingContext : PendingInventory)
            .SingleOrDefaultAsync(token);
        if (row == null)
            return false;
        var envelope = row.Envelope();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        try
        {
            await channel.BasicPublishAsync(
                settings.ExchangeName,
                envelope.EventType + ".v1",
                mandatory: true,
                basicProperties: new BasicProperties
                {
                    Persistent = true,
                    ContentType = "application/x-protobuf",
                    MessageId = envelope.MessageId,
                },
                body: envelope.ToByteArray(),
                cancellationToken: timeout.Token
            );
        }
        catch (Exception) when (!token.IsCancellationRequested)
        {
            await db.Database.ExecuteSqlAsync(
                context
                    ? (FormattableString)
                        $"UPDATE reward_context_evidence SET attempts=attempts+1 WHERE id={row.Id}"
                    : $"UPDATE inventory_evidence SET attempts=attempts+1 WHERE id={row.Id}",
                token
            );
            await tx.CommitAsync(token);
            throw;
        }
        await db.Database.ExecuteSqlAsync(
            context
                ? (FormattableString)
                    $"UPDATE reward_context_evidence SET published_at={clock.UtcNow} WHERE id={row.Id}"
                : $"UPDATE inventory_evidence SET published_at={clock.UtcNow} WHERE id={row.Id}",
            token
        );
        await tx.CommitAsync(token);
        return true;
    }

    private async Task SubscribeAsync(IChannel channel, CancellationToken token)
    {
        await channel.BasicQosAsync(0, 1, false, token);
        var stopped = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var consumer = new AsyncEventingBasicConsumer(channel);
        channel.ChannelShutdownAsync += (_, _) =>
        {
            stopped.TrySetException(new IOException("Inventory closure channel closed."));
            return Task.CompletedTask;
        };
        consumer.UnregisteredAsync += (_, _) =>
        {
            stopped.TrySetException(new IOException("Inventory closure cancelled."));
            return Task.CompletedTask;
        };
        consumer.ReceivedAsync += async (_, delivery) =>
        {
            try
            {
                if (delivery.RoutingKey == ClosureKey && await ReceiveAsync(delivery, token))
                    await channel.BasicAckAsync(delivery.DeliveryTag, false, token);
                else
                    await channel.BasicRejectAsync(delivery.DeliveryTag, false, token);
            }
            catch (Exception e)
            {
                // A failed transaction leaves the message unacknowledged for broker redelivery.
                stopped.TrySetException(e);
            }
        };
        await channel.BasicConsumeAsync(settings.RunClosureQueueName, false, consumer, token);
        await stopped.Task.WaitAsync(token);
    }

    private static bool ValidId(string id) =>
        Guid.TryParseExact(id, "D", out var value) && value != Guid.Empty && value.ToString() == id;

    private async Task<bool> ReceiveAsync(BasicDeliverEventArgs delivery, CancellationToken token)
    {
        GameEventEnvelope message;
        try
        {
            message = GameEventEnvelope.Parser.ParseFrom(delivery.Body.Span);
        }
        catch (InvalidProtocolBufferException)
        {
            return false;
        }
        var end = message.DungeonRunEnded;
        if (
            end == null
            || message.ProducerSquad != 1
            || message.EventVersion != 1
            || message.EnvelopeVersion != 1
            || message.EventType != "dungeon.dungeon-run-ended"
            || !ValidId(message.MessageId)
            || !ValidId(message.TransactionId)
            || message.OccurredAt == null
            || message.MessageId != delivery.BasicProperties.MessageId
            || !ValidId(end.DungeonId)
            || end.CompletionRevision > int.MaxValue
            || end.Participants.Count is < 1 or > 4
            || end.Participants.Any(a => !ValidId(a.PlayerId) || !ValidId(a.HeroId))
            || end.Participants.Select(a => a.HeroId).Distinct().Count() != end.Participants.Count
            || end.Evidence.Count > 4
            || end.Evidence.Any(a => !ValidId(a.HeroId))
            || end.Evidence.Select(a => a.HeroId).Distinct().Count() != end.Evidence.Count
        )
            return false;
        var participants = end.Participants.ToDictionary(
            a => Guid.Parse(a.HeroId),
            a => Guid.Parse(a.PlayerId)
        );
        var roster = end.Evidence.Select(e => Guid.Parse(e.HeroId)).ToHashSet();
        if (
            (end.Complete && !roster.IsSupersetOf(participants.Keys))
            || roster.Union(participants.Keys).Count() > 4
        )
            return false;
        var run = Guid.Parse(end.DungeonId);
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<RewardDbContext>();
        await using var tx = await db.Database.BeginTransactionAsync(token);
        // Leavers have no terminal Actor. Use the owner from the entry snapshot for those heroes.
        foreach (var hero in roster.Union(participants.Keys).Order())
        {
            var stream = new InventoryStream(db, run, hero);
            try
            {
                await stream.LockAsync(
                    participants.TryGetValue(hero, out var owner) ? owner : null,
                    token
                );
            }
            catch (ConsumptionIdempotencyKeyConflictException)
            {
                // A contradictory hero/player pair is a permanent error. Roll back the roster and reject.
                return false;
            }
            await stream.CloseAsync(Math.Max(1, (int)end.CompletionRevision), clock.UtcNow, token);
        }
        await tx.CommitAsync(token);
        return true;
    }
}
