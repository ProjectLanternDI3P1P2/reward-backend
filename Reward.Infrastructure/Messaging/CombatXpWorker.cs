using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using Reward.Domain.Entities;
using Reward.Domain.Services;
using Reward.Infrastructure.Persistence;

namespace Reward.Infrastructure.Messaging;

/// <summary>
/// Drains persisted rolls even when no new combat arrives. The two dedicated routes are
/// provisioned by GitOps and require no topology permissions on the Reward account.
/// </summary>
public sealed class CombatXpWorker(
    IServiceScopeFactory scopes,
    IOptions<RabbitMqOptions> options,
    IClock clock,
    ILogger<CombatXpWorker> logger
) : BackgroundService
{
    public const string RoutingKey = "rewards.combat-xp.v1";
    private readonly RabbitMqOptions settings = options.Value;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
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

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var connection = await factory.CreateConnectionAsync(stoppingToken);
                await using var channel = await connection.CreateChannelAsync(
                    new CreateChannelOptions(
                        publisherConfirmationsEnabled: true,
                        publisherConfirmationTrackingEnabled: true
                    ),
                    stoppingToken
                );
                while (!stoppingToken.IsCancellationRequested)
                {
                    bool published = await PublishNextAsync(channel, stoppingToken);
                    var delivery = await channel.BasicGetAsync(
                        settings.CombatResolvedQueueName,
                        autoAck: false,
                        stoppingToken
                    );
                    if (delivery is not null)
                    {
                        await HandleAsync(channel, delivery, stoppingToken);
                    }
                    else if (!published)
                    {
                        await Task.Delay(TimeSpan.FromMilliseconds(500), stoppingToken);
                    }
                }
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                // Closing the channel requeues any unacknowledged input. Unconfirmed rolls
                // remain pending in PostgreSQL, including failures after input acknowledgement.
                logger.LogWarning(exception, "Combat XP delivery failed, retrying");
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
            }
        }
    }

    private async Task HandleAsync(
        IChannel channel,
        BasicGetResult delivery,
        CancellationToken token
    )
    {
        var command = CombatResolutionDecoder.Decode(
            delivery.Body,
            delivery.BasicProperties.MessageId
        );
        if (delivery.RoutingKey != CombatResolutionDecoder.RoutingKey || command is null)
        {
            logger.LogWarning(
                "Rejected malformed combat result {MessageId}",
                delivery.BasicProperties.MessageId
            );
            await channel.BasicRejectAsync(delivery.DeliveryTag, requeue: false, token);
            return;
        }

        if (command.IsSimulated)
        {
            await channel.BasicAckAsync(delivery.DeliveryTag, multiple: false, token);
            return;
        }

        await using var scope = scopes.CreateAsyncScope();
        try
        {
            await scope
                .ServiceProvider.GetRequiredService<ISender>()
                .Send<CombatXpRoll?>(command, token);
        }
        catch (OverflowException exception)
        {
            logger.LogWarning(
                exception,
                "Combat {CombatId} exceeds the XP contract range",
                command.Combat.CombatId
            );
            await channel.BasicRejectAsync(delivery.DeliveryTag, requeue: false, token);
            return;
        }

        // The command transaction has committed the roll and immutable outgoing message.
        await channel.BasicAckAsync(delivery.DeliveryTag, multiple: false, token);
    }

    private async Task<bool> PublishNextAsync(IChannel channel, CancellationToken token)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<RewardDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync(token);
        var roll = await db
            .CombatXpRolls.FromSqlRaw(
                """
                SELECT * FROM combat_xp_roll
                WHERE published_at_utc IS NULL
                ORDER BY occurred_at_utc, combat_id
                FOR UPDATE SKIP LOCKED
                LIMIT 1
                """
            )
            .SingleOrDefaultAsync(token);
        if (roll is null)
        {
            await transaction.CommitAsync(token);
            return false;
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        await channel.BasicPublishAsync(
            settings.CombatXpExchangeName,
            RoutingKey,
            mandatory: true,
            basicProperties: new BasicProperties
            {
                ContentType = "application/x-protobuf",
                MessageId = roll.MessageId.ToString("D"),
                Persistent = true,
            },
            body: roll.Payload,
            cancellationToken: timeout.Token
        );
        roll.PublishedAtUtc = clock.UtcNow;
        await db.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
        return true;
    }
}
