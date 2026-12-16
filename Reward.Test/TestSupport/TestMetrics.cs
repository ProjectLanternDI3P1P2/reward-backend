using System.Diagnostics.Metrics;
using Microsoft.Extensions.DependencyInjection;
using Reward.Application.Observability;

namespace Reward.Test.TestSupport;

/// <summary>Real <see cref="RewardMetrics"/> on an isolated meter factory, for unit tests.</summary>
public static class TestMetrics
{
    public static RewardMetrics Create() => Create(out _);

    public static RewardMetrics Create(out IMeterFactory meterFactory)
    {
        meterFactory = new ServiceCollection()
            .AddMetrics()
            .BuildServiceProvider()
            .GetRequiredService<IMeterFactory>();
        return new RewardMetrics(meterFactory);
    }
}
