namespace Reward.Application.Features.RewardUseCase.GenerateChestLoot;

/// <summary>Returns a generated or replayed immutable chest reward.</summary>
public sealed record GenerateChestLootResult(
    Guid RewardId,
    Guid DungeonRunId,
    Guid ChestId,
    Guid LootTableId,
    int Floor,
    string Difficulty,
    bool AlreadyGenerated,
    string State,
    IReadOnlyList<GeneratedChestLootItem> Items,
    Guid? OpenerHeroId = null
);

/// <summary>Describes one aggregated catalogue item in a chest reward.</summary>
public sealed record GeneratedChestLootItem(Guid ItemId, string Name, string Rarity, int Quantity)
{
    public string Type { get; init; } = string.Empty;
    public string VisualKey { get; init; } = string.Empty;
}
