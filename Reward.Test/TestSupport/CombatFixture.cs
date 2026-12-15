using Google.Protobuf.WellKnownTypes;
using Progression.Combat.V1;

namespace Reward.Test.TestSupport;

internal static class CombatFixture
{
    public static CombatResolved Victory() =>
        new()
        {
            MessageId = Guid.NewGuid().ToString(),
            CombatId = Guid.NewGuid().ToString(),
            RunId = Guid.NewGuid().ToString(),
            GameSessionId = Guid.NewGuid().ToString(),
            DungeonLevel = 5,
            Floor = 4,
            Won = true,
            OccurredAt = Timestamp.FromDateTimeOffset(DateTimeOffset.UtcNow),
            Participants = { Participant(), Participant() },
        };

    private static CombatParticipant Participant() =>
        new() { PlayerId = Guid.NewGuid().ToString(), HeroId = Guid.NewGuid().ToString() };
}
