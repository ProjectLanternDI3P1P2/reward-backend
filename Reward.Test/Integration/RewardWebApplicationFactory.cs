using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Reward.Application.Ports;
using Reward.Infrastructure.Persistence;
using Reward.Infrastructure.Persistence.Seeding;

namespace Reward.Test.Integration;

public sealed class RewardWebApplicationFactory(string connectionString)
    : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureAppConfiguration(configuration =>
        {
            configuration.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["ConnectionStrings:DefaultConnection"] = connectionString,
                    ["RabbitMq:Enabled"] = "false",
                }
            );
        });

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<RewardDbContext>>();
            services.RemoveAll<RewardDbContext>();
            services.RemoveAll<IOptions<DatabaseOptions>>();
            services.AddSingleton<IOptions<DatabaseOptions>>(
                Options.Create(new DatabaseOptions { DefaultConnection = connectionString })
            );
            services.AddDbContext<RewardDbContext>(options => options.UseNpgsql(connectionString));
            // Each test owns its data: the catalogue must not be filled in behind its back.
            services.Remove(
                services.Single(service =>
                    service.ImplementationType == typeof(CatalogueInitializer)
                )
            );
            // Player is not running: ownership answers come from a deterministic stand-in.
            services.RemoveAll<IHeroProfileClient>();
            services.AddScoped<IHeroProfileClient, IntegrationHeroProfileClient>();
        });
    }
}
