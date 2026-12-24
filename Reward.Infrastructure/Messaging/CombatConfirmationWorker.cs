using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using Reward.Domain.Services;
using Reward.Infrastructure.Persistence;

namespace Reward.Infrastructure.Messaging;

/// <summary>A missing Combat binding must never block the XP delivery queue.</summary>
public sealed class CombatConfirmationWorker(
    IServiceScopeFactory scopes,
    IOptions<RabbitMqOptions> options,
    IClock clock,
    ILogger<CombatConfirmationWorker> logger
) : BackgroundService
{
    public const string RoutingKey = "rewards.combat-confirmed.v1";

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var settings = options.Value;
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
                    new CreateChannelOptions(true, true),
                    stoppingToken
                );
                while (!stoppingToken.IsCancellationRequested)
                {
                    if (!await PublishAsync(channel, stoppingToken))
                        await Task.Delay(TimeSpan.FromSeconds(1), stoppingToken);
                }
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogWarning(exception, "Combat confirmation still pending, retrying");
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
            }
        }
    }

    private async Task<bool> PublishAsync(IChannel channel, CancellationToken token)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<RewardDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync(token);
        var row = await db
            .CombatRewardConfirmations.FromSqlRaw(
                """
                SELECT * FROM combat_reward_confirmations WHERE "PublishedAt" IS NULL
                ORDER BY "ConfirmedAt", "CombatId" FOR UPDATE SKIP LOCKED LIMIT 1
                """
            )
            .SingleOrDefaultAsync(token);
        if (row is null)
            return false;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        await channel.BasicPublishAsync(
            options.Value.CombatXpExchangeName,
            RoutingKey,
            mandatory: true,
            basicProperties: new BasicProperties
            {
                MessageId = row.MessageId.ToString("D"),
                Persistent = true,
                ContentType = "application/x-protobuf",
            },
            body: row.Payload,
            cancellationToken: timeout.Token
        );
        row.PublishedAt = clock.UtcNow;
        await db.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
        return true;
    }
}
