using System.Reflection;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Reward.Application.Authorization;
using Reward.Application.Observability;
using Reward.Application.PipelineBehavior;

namespace Reward.Application;

public static class ApplicationServiceRegistration
{
    public static IServiceCollection AddApplicationServices(this IServiceCollection services)
    {
        return services
            .AddScoped<HeroAccessContext>()
            .AddSingleton<RewardMetrics>()
            .ConfigureMediatR()
            .ConfigureFluentValidation();
    }

    private static IServiceCollection ConfigureMediatR(this IServiceCollection services)
    {
        services.AddMediatR(cf =>
        {
            cf.RegisterServicesFromAssemblies(Assembly.GetExecutingAssembly());
            // Outermost so KPI measurements reflect the transaction outcome.
            cf.AddOpenBehavior(typeof(InventoryMetricsBehavior<,>));
            cf.AddOpenBehavior(typeof(ValidationBehavior<,>));
            cf.AddOpenBehavior(typeof(HeroOwnershipBehavior<,>));
            cf.AddOpenBehavior(typeof(LoggingBehavior<,>));
        });

        return services;
    }

    private static IServiceCollection ConfigureFluentValidation(this IServiceCollection services)
    {
        return services.AddValidatorsFromAssembly(Assembly.GetExecutingAssembly());
    }
}
