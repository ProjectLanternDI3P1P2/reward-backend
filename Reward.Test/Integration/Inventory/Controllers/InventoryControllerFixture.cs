namespace Reward.Test.Integration.Inventory.Controllers;

public sealed class InventoryControllerFixture : IAsyncLifetime
{
    private const string DatabaseName = "reward_test_inventory";
    private TestDatabase? database;
    private RewardWebApplicationFactory? factory;

    public IServiceProvider Services =>
        factory?.Services ?? throw new InvalidOperationException("Fixture not initialized.");

    /// <summary>A client acting as the player who owns the heroes, as the gateway forwards it.</summary>
    public HttpClient HttpClient
    {
        get
        {
            HttpClient client =
                factory?.CreateClient()
                ?? throw new InvalidOperationException("Fixture not initialized.");
            client.DefaultRequestHeaders.Add("X-User-Id", IntegrationHeroProfileClient.OwnerUserId);
            return client;
        }
    }

    public async ValueTask InitializeAsync()
    {
        database = await TestDatabase.CreateAsync(DatabaseName);
        factory = new RewardWebApplicationFactory(database.ConnectionString);
        await database.ResetAsync();
    }

    public Task ResetAsync() => database?.ResetAsync() ?? Task.CompletedTask;

    public async ValueTask DisposeAsync()
    {
        factory?.Dispose();
        if (database is not null)
        {
            await database.DisposeAsync();
        }
    }
}
