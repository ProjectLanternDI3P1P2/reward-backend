using FluentAssertions;
using Google.Protobuf;
using Progression.Combat.V1;
using Reward.Infrastructure.Messaging;
using Reward.Test.TestSupport;

namespace Reward.Test.Infrastructure.Messaging;

public sealed class CombatResolutionDecoderTests
{
    [Fact]
    public void Decode_RejectsUnreadableOrMismatchedInput()
    {
        CombatResolved valid = CombatFixture.Victory();
        CombatResolutionDecoder.Decode(new byte[] { 0x80 }, valid.MessageId).Should().BeNull();
        CombatResolutionDecoder
            .Decode(valid.ToByteArray(), Guid.NewGuid().ToString())
            .Should()
            .BeNull();
    }

    [Fact]
    public void Decode_RejectsInvalidContextAndDuplicateHeroes()
    {
        Action<CombatResolved>[] invalidations =
        [
            x => x.MessageId = "",
            x => x.CombatId = Guid.Empty.ToString(),
            x => x.RunId = "bad",
            x => x.GameSessionId = "",
            x => x.ClearWon(),
            x => x.DungeonLevel = 0,
            x => x.Floor = 0,
            x => x.Floor = 5,
            x => x.Participants.Clear(),
            x => x.OccurredAt = null,
            x => x.OccurredAt.Nanos = -1,
            x => x.Participants[1].HeroId = x.Participants[0].HeroId,
            x => x.Participants[1].HeroId = "",
            x => x.Participants[0].PlayerId = "",
        ];
        foreach (Action<CombatResolved> invalidate in invalidations)
        {
            CombatResolved input = CombatFixture.Victory();
            invalidate(input);
            CombatResolutionDecoder.Decode(input.ToByteArray(), input.MessageId).Should().BeNull();
        }
    }
}
