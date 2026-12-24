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
            x => x.PartySize = -1,
            x => x.PartySize = 1,
            x => x.PartySize = 5,
            x => x.Participants.Clear(),
            x => x.OccurredAt = null,
            x => x.OccurredAt.Nanos = -1,
            x => x.Participants[1].HeroId = x.Participants[0].HeroId,
            x => x.Participants[1].HeroId = "",
            x => x.Participants[0].PlayerId = "",
            x => x.Participants[0].StateKnown = false,
            x => x.EncounterId = Guid.NewGuid().ToString(), // missing StateKnown on new reports
            x => x.EncounterId = "bad",
        ];
        foreach (Action<CombatResolved> invalidate in invalidations)
        {
            CombatResolved input = CombatFixture.Victory();
            invalidate(input);
            CombatResolutionDecoder.Decode(input.ToByteArray(), input.MessageId).Should().BeNull();
        }
    }

    [Fact]
    public void Decode_LeavesTheKnockedOutHeroesOutOfTheEarners()
    {
        CombatResolved input = CombatFixture.Victory();
        input.Participants[1].KnockedOut = true;

        var command = CombatResolutionDecoder.Decode(input.ToByteArray(), input.MessageId);

        command!
            .Combat.Participants.Select(hero => hero.HeroId)
            .Should()
            .Equal(input.Participants[0].HeroId);
    }

    [Fact]
    public void Decode_ARunStartedByAGroupKeepsItsSizeWhoeverIsStanding()
    {
        CombatResolved input = CombatFixture.Victory();
        input.Participants.RemoveAt(1);
        input.PartySize = 3;

        var command = CombatResolutionDecoder.Decode(input.ToByteArray(), input.MessageId);

        command!.Combat.PartySize.Should().Be(3);
        command.Combat.Participants.Should().ContainSingle();
    }

    [Fact]
    public void Decode_WithoutAPartySize_KeepsTheFighterCountSeparateFromTheStartingSize()
    {
        CombatResolved input = CombatFixture.Victory();

        var command = CombatResolutionDecoder.Decode(input.ToByteArray(), input.MessageId);

        command!.Combat.PartySize.Should().Be(0);
        command.FighterCount.Should().Be(2);
    }

    [Fact]
    public void Decode_AWonFightWithNobodyStanding_HasNoRecipients()
    {
        CombatResolved input = CombatFixture.Victory();
        foreach (CombatParticipant hero in input.Participants)
        {
            hero.KnockedOut = true;
        }

        CombatResolutionDecoder
            .Decode(input.ToByteArray(), input.MessageId)!
            .Combat.Participants.Should()
            .BeEmpty();
    }
}
