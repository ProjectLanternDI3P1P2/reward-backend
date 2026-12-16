using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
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
