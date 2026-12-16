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
            || combat.Participants.Count == 0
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
        };
        var heroes = new HashSet<string>();
        foreach (var actor in combat.Participants)
        {
            if (!ValidId(actor.PlayerId) || !ValidId(actor.HeroId) || !heroes.Add(actor.HeroId))
            {
                return null;
            }

            snapshot.Participants.Add(
                new RewardedParticipant { PlayerId = actor.PlayerId, HeroId = actor.HeroId }
            );
        }

        return new RecordCombatXpCommand(snapshot);
    }

    private static bool ValidId(string value) =>
        Guid.TryParseExact(value, "D", out var id) && id != Guid.Empty && id.ToString("D") == value;
}
