using Google.Protobuf;
using Progression.Combat.V1;
using Reward.Application.Features.RewardUseCase.GrantEnemyLoot;
using Reward.Application.Features.RewardUseCase.RecordCombatXp;
using Reward.Contracts.Events.V1;
using Reward.Domain.Enums;
using Reward.Domain.ValueObjects;
using Reward.Infrastructure.Persistence.Seeding;

namespace Reward.Infrastructure.Messaging;

/// <summary>Translates a direct Dungeon event into Reward's frozen combat context.</summary>
public static class CombatResolutionDecoder
{
    public const string RoutingKey = "dungeon.combat-resolved.v1";

    public static RecordCombatXpCommand? Decode(ReadOnlyMemory<byte> body, string? messageId)
    {
        CombatResolved combat;
        try
        {
            combat = CombatResolved.Parser.ParseFrom(body.Span);
        }
        catch (InvalidProtocolBufferException)
        {
            return null;
        }

        if (
            !ValidContext(combat, messageId)
            || combat.DefeatedMonsters.Any(m => !ValidId(m.ElementId))
            || combat.DefeatedMonsters.Select(m => m.ElementId).Distinct().Count()
                != combat.DefeatedMonsters.Count
        )
            return null;

        var snapshot = new RewardedCombat
        {
            MessageId = combat.MessageId,
            CombatId = combat.CombatId,
            RunId = combat.RunId,
            GameSessionId = combat.GameSessionId,
            DungeonLevel = combat.DungeonLevel,
            Floor = combat.Floor,
            OccurredAt = combat.OccurredAt,
            Won = combat.Won,
            // Zero means unknown. A combat's fighters cannot establish the initial run roster.
            PartySize = combat.PartySize,
        };
        var heroes = new HashSet<string>();
        var players = new HashSet<string>();
        foreach (var actor in combat.Participants)
        {
            if (
                !ValidId(actor.PlayerId)
                || !ValidId(actor.HeroId)
                || !heroes.Add(actor.HeroId)
                || !players.Add(actor.PlayerId)
                || ((combat.HasEncounterId || actor.HasStateKnown) && !actor.StateKnown)
            )
            {
                return null;
            }

            // A hero knocked out earns nothing from the fight it fell in (ADR-GLOB-015).
            if (!actor.KnockedOut)
            {
                snapshot.Participants.Add(
                    new RewardedParticipant { PlayerId = actor.PlayerId, HeroId = actor.HeroId }
                );
            }
        }

        // Validate the entire message before acknowledging a simulation. An older
        // report without provenance retains its XP path but cannot grant loot.
        if (!combat.Won || !combat.HasIsSimulated || combat.IsSimulated)
            return new RecordCombatXpCommand(
                snapshot,
                combat.Participants.Count,
                [],
                combat.IsSimulated
            );

        // No survivors is an explicit no-beneficiary decision, never an XP draw.
        var recipients = snapshot
            .Participants.Select(p => new ActivityParticipant(
                Guid.Parse(p.PlayerId),
                Guid.Parse(p.HeroId),
                ParticipationStatus.Active
            ))
            .ToArray();
        var grants = combat
            .DefeatedMonsters.Select(m => new GrantEnemyLootCommand(
                Guid.Parse(combat.RunId),
                Guid.Parse(m.ElementId),
                m.IsBoss ? RewardSourceType.Boss : RewardSourceType.Monster,
                m.IsBoss
                    ? ConsumableLootSeed.BossLootTableId
                    : ConsumableLootSeed.MonsterLootTableId,
                CombatOutcome.Won,
                recipients,
                Guid.Parse(combat.CombatId)
            )
            {
                MonsterDefinitionId =
                    m.IsBoss && Guid.TryParse(m.MonsterDefinitionId, out var definition)
                        ? definition
                        : null,
            })
            .ToArray();
        return new RecordCombatXpCommand(snapshot, combat.Participants.Count, grants);
    }

    private static bool ValidContext(CombatResolved combat, string? messageId)
    {
        if (
            combat.MessageId != messageId
            || !ValidId(combat.MessageId)
            || !ValidId(combat.CombatId)
            || !ValidId(combat.RunId)
            || !ValidId(combat.GameSessionId)
            || !combat.HasWon
            || (combat.HasEncounterId && !ValidId(combat.EncounterId))
            || combat.DungeonLevel < 1
            || combat.Floor is < 1 or > 4
            || combat.Participants.Count is < 1 or > 4
            || combat.PartySize is < 0 or > 4
            || (combat.PartySize != 0 && combat.PartySize < combat.Participants.Count)
            || combat.OccurredAt is null
        )
        {
            return false;
        }

        try
        {
            _ = combat.OccurredAt.ToDateTimeOffset();
        }
        catch (InvalidOperationException)
        {
            return false;
        }

        return true;
    }

    private static bool ValidId(string value) =>
        Guid.TryParseExact(value, "D", out var id) && id != Guid.Empty && id.ToString("D") == value;
}
