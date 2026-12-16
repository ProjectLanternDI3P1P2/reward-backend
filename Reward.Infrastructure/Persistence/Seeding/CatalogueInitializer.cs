using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Reward.Infrastructure.Persistence.Seeding;

/// <summary>
/// Fills in the game catalogue when the API starts. <c>--migrate</c> only creates the schema, so
/// without this a deployed database has no loot table and every chest opening fails.
/// Runs beside the API and retries: a database that is not ready must not stop the service.
/// </summary>
public sealed class CatalogueInitializer(
    IServiceScopeFactory scopeFactory,
    ILogger<CatalogueInitializer> logger
) : BackgroundService
{
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(15);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await InitializeAsync(stoppingToken);
                logger.LogInformation("The reward catalogue is ready");
                return;
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError(exception, "Failed to initialize the reward catalogue, retrying");
                await Task.Delay(RetryDelay, stoppingToken);
            }
        }
    }

    /// <summary>Adds the missing catalogue rows, all or none, one replica at a time.</summary>
    public async Task InitializeAsync(CancellationToken cancellationToken)
    {
        await using AsyncServiceScope scope = scopeFactory.CreateAsyncScope();
        RewardDbContext context = scope.ServiceProvider.GetRequiredService<RewardDbContext>();
        await using IDbContextTransaction transaction =
            await context.Database.BeginTransactionAsync(cancellationToken);
        await context.Database.ExecuteSqlRawAsync(
            "SELECT pg_advisory_xact_lock(hashtextextended('reward-catalogue', 0))",
            cancellationToken
        );
        await DataSeeder.SeedCatalogueAsync(context, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }
}
