using Microsoft.EntityFrameworkCore;
using Reward.Infrastructure.Persistence;

namespace Reward.Test.Integration.Messaging;

/// <summary>Migrated PostgreSQL database for the outbox: its row locks need the real engine.</summary>
public sealed class OutboxPublicationFixture : IAsyncLifetime
{
    private const string DatabaseName = "reward_outbox_publication_test";
    private TestDatabase? database;

    private TestDatabase Database =>
        database ?? throw new InvalidOperationException("The fixture is not initialized.");

    public async ValueTask InitializeAsync() =>
        database = await TestDatabase.CreateAsync(DatabaseName);

    public Task ResetAsync() => Database.ResetAsync();

    public RewardDbContext CreateDbContext() =>
        new(
            new DbContextOptionsBuilder<RewardDbContext>()
                .UseNpgsql(Database.ConnectionString)
                .Options
        );

    public async ValueTask DisposeAsync()
    {
        if (database is not null)
        {
            await database.DisposeAsync();
        }
    }
}
