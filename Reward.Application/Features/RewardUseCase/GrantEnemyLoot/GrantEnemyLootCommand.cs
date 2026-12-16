using Reward.Application.Abstractions;
using Reward.Domain.Enums;
using Reward.Domain.ValueObjects;

namespace Reward.Application.Features.RewardUseCase.GrantEnemyLoot;

/// <summary>
/// Grants the loot of a defeated enemy to every eligible participant of the combat.
/// The loot is drawn from the loot table configured for that enemy, and only when the
/// combat was won.
/// </summary>
/// <param name="Reserve">
/// True for the first step of the end-of-combat saga: the loot is drawn and persisted as a
/// pending reward whose items are reserved, until Combat confirms or releases it. A
/// participant's player id may then be empty, since Combat only knows heroes.
/// </param>
public sealed record GrantEnemyLootCommand(
    Guid RunId,
    Guid EnemyId,
    RewardSourceType EnemyType,
    Guid LootTableId,
    CombatOutcome Outcome,
    IReadOnlyList<ActivityParticipant> Participants,
    bool Reserve = false
) : ICommand<GrantEnemyLootResult>;
