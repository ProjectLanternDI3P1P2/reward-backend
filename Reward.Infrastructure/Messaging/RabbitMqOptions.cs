namespace Reward.Infrastructure.Messaging;

public sealed class RabbitMqOptions
{
    public const string SectionName = "RabbitMq";

    public bool Enabled { get; init; }
    public bool PublishContextFacts { get; init; }
    public bool PublishInventoryFacts { get; init; }
    public bool ConsumeRunClosures { get; init; }
    public string RunClosureQueueName { get; init; } = "reward.dungeon-run-ended";
    public bool PublishCombatConfirmations { get; init; }
    public bool ConsumeCombatXp { get; init; }
    public string CombatResolvedQueueName { get; init; } = "reward.combat-resolved";
    public string CombatXpExchangeName { get; init; } = "rewards.progression";
    public string HostName { get; init; } = "localhost";
    public int Port { get; init; } = 5672;
    public string VirtualHost { get; init; } = "/";
    public string UserName { get; init; } = "guest";
    public string Password { get; init; } = "guest";
    public string ExchangeName { get; init; } = "reward.events";
    public string? ChestRoutingQueueName { get; init; }
}
