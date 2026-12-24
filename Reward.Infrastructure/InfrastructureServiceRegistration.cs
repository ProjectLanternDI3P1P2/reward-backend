using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Npgsql;
using Reward.Application.Features.RewardUseCase.RecordCombatXp;
using Reward.Application.Ports;
using Reward.Domain.Services;
using Reward.Infrastructure.Evidence;
using Reward.Infrastructure.Grpc;
using Reward.Infrastructure.Messaging;
using Reward.Infrastructure.Persistence;
using Reward.Infrastructure.Persistence.Seeding;
using Reward.Infrastructure.PipelineBehavior;
using Reward.Infrastructure.Services;

namespace Reward.Infrastructure;

/// <summary>Registers Reward infrastructure adapters and persistence services.</summary>
public static class InfrastructureServiceRegistration
{
    /// <summary>Adds infrastructure services using the supplied application configuration.</summary>
    public static IServiceCollection AddInfrastructureServices(
        this IServiceCollection services,
        IConfiguration configuration
    )
    {
        DatabaseOptions databaseOptions = configuration
            .GetSection(DatabaseOptions.SectionName)
            .Get<DatabaseOptions>()
            ?? new DatabaseOptions();

        // Register process-wide stateless services before scoped persistence adapters.
        return services
            .AddSingleton(Options.Create(databaseOptions))
            .AddSingleton<IClock, SystemClock>()
            .AddSingleton<IRandomNumberGenerator, SystemRandomNumberGenerator>()
            .AddSingleton<LootSelectionService>()
            .AddSingleton<BossLootSelectionService>()
            .AddSingleton<IRandomSource, CryptoRandomSource>()
            .AddTransient(typeof(IPipelineBehavior<,>), typeof(CommandTransactionBehavior<,>))
            .AddScoped<InventoryJournal>()
            .AddScoped<InventoryBoundary>()
            .AddScoped<ICombatLootSettlement, CombatLootSettlement>()
            .AddEfConnection()
            .AddRepositories()
            .AddHostedService<CatalogueInitializer>()
            .AddGrpcConfiguration(configuration)
            .AddMessaging(configuration);
    }

    private static IServiceCollection AddRepositories(this IServiceCollection services)
    {
        return services.Scan(scan =>
            scan.FromAssembliesOf(typeof(InfrastructureServiceRegistration))
                .AddClasses(classes => classes.Where(c => c.Name.EndsWith("Repository")))
                .AsImplementedInterfaces()
                .WithScopedLifetime()
        );
    }

    private static IServiceCollection AddEfConnection(this IServiceCollection services)
    {
        return services.AddDbContext<RewardDbContext>(
            (serviceProvider, options) =>
            {
                DatabaseOptions databaseOptions = serviceProvider
                    .GetRequiredService<IOptions<DatabaseOptions>>()
                    .Value;
                string connectionString = GetConnectionString(databaseOptions);

                options.UseNpgsql(connectionString);
            }
        );
    }

    private static string GetConnectionString(DatabaseOptions databaseOptions)
    {
        string connectionString = databaseOptions.DefaultConnection
            ?? throw new InvalidOperationException(
                "ConnectionStrings:DefaultConnection is missing in the configuration."
            );

        if (string.IsNullOrWhiteSpace(databaseOptions.PasswordFile))
        {
            return connectionString;
        }

        if (!File.Exists(databaseOptions.PasswordFile))
        {
            throw new InvalidOperationException(
                $"The database password file '{databaseOptions.PasswordFile}' does not exist."
            );
        }

        string password = File.ReadAllText(databaseOptions.PasswordFile).TrimEnd('\r', '\n');
        if (string.IsNullOrEmpty(password))
        {
            throw new InvalidOperationException(
                $"The database password file '{databaseOptions.PasswordFile}' is empty."
            );
        }

        var connectionStringBuilder = new NpgsqlConnectionStringBuilder(connectionString)
        {
            Password = password,
        };

        return connectionStringBuilder.ConnectionString;
    }
}
