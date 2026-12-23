using Google.Protobuf;
using Progression.Combat.V1;
using Reward.Application.Features.RewardUseCase.RecordCombatXp;
using Reward.Contracts.Events.V1;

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
            combat.MessageId != messageId
            || !ValidId(combat.MessageId)
            || !ValidId(combat.CombatId)
            || !ValidId(combat.RunId)
            || !ValidId(combat.GameSessionId)
            || !combat.HasWon
            || combat.DungeonLevel < 1
            || combat.Floor is < 1 or > 4
            || combat.Participants.Count is < 1 or > 4
            || combat.PartySize is < 0 or > 4
            || (combat.PartySize != 0 && combat.PartySize < combat.Participants.Count)
            || combat.OccurredAt is null
        )
        {
            return null;
        }

        try
        {
            _ = combat.OccurredAt.ToDateTimeOffset();
        }
        catch (InvalidOperationException)
        {
            return null;
        }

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
        foreach (var actor in combat.Participants)
        {
            if (!ValidId(actor.PlayerId) || !ValidId(actor.HeroId) || !heroes.Add(actor.HeroId))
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

        // A won fight with nobody standing is not one: nothing to reward.
        return snapshot.Participants.Count == 0
            ? null
            : new RecordCombatXpCommand(snapshot, combat.Participants.Count);
    }

    private static bool ValidId(string value) =>
        Guid.TryParseExact(value, "D", out var id) && id != Guid.Empty && id.ToString("D") == value;
}
