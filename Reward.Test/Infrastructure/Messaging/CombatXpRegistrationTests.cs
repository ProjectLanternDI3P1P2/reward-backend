using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Reward.Infrastructure.Evidence;
using Reward.Infrastructure.Messaging;

namespace Reward.Test.Infrastructure.Messaging;

public sealed class CombatXpRegistrationTests
{
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public void AddMessaging_CombatXpAndChestPublishingAreIndependent(bool xp, bool chest)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["RabbitMq:ConsumeCombatXp"] = xp.ToString(),
                    ["RabbitMq:Enabled"] = chest.ToString(),
                }
            )
            .Build();
        var services = new ServiceCollection().AddMessaging(configuration);
        var workers = services
            .Where(x => x.ServiceType == typeof(IHostedService))
            .Select(x => x.ImplementationType)
            .ToList();

        workers.Contains(typeof(CombatXpWorker)).Should().Be(xp);
        workers.Contains(typeof(OutboxPublisherWorker)).Should().Be(chest);
    }

    [Theory]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(false, false, true)]
    [InlineData(true, true, true)]
    [InlineData(false, false, false)]
    public void AddMessaging_registers_one_worker_for_enabled_evidence_channels(
        bool context,
        bool inventory,
        bool closures
    )
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["RabbitMq:PublishContextFacts"] = context.ToString(),
                    ["RabbitMq:PublishInventoryFacts"] = inventory.ToString(),
                    ["RabbitMq:ConsumeRunClosures"] = closures.ToString(),
                }
            )
            .Build();
        var services = new ServiceCollection().AddMessaging(config);
        var count = services.Count(d =>
            d.ServiceType == typeof(IHostedService)
            && d.ImplementationType == typeof(InventoryEvidenceWorker)
        );
        count.Should().Be(context || inventory || closures ? 1 : 0);
    }

    [Theory]
    [InlineData("CombatResolvedQueueName")]
    [InlineData("CombatXpExchangeName")]
    public void AddMessaging_RejectsEmptyCombatRoutes(string name)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["RabbitMq:ConsumeCombatXp"] = "true",
                    [$"RabbitMq:{name}"] = "",
                }
            )
            .Build();
        Action add = () => new ServiceCollection().AddMessaging(configuration);
        add.Should().Throw<InvalidOperationException>();
    }
}
