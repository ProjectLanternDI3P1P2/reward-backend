using FluentAssertions;
using Google.Protobuf;
using Moq;
using Reward.Application.Features.RewardUseCase.RecordCombatXp;
using Reward.Contracts.Events.V1;
using Reward.Domain.Repositories;
using Reward.Domain.Services;
using Reward.Infrastructure.Messaging;
using Reward.Test.TestSupport;

namespace Reward.Test.Features.RewardUseCase;

public sealed class RecordCombatXpCommandHandlerTests
{
    [Theory]
    [InlineData(0, true, 85)]
    [InlineData(0, false, 100)]
    [InlineData(1, false, 100)]
    [InlineData(3, false, 85)]
    public async Task Handle_UsesPreKoCountOnlyForLegacyDraws(
        int startingSize,
        bool hasFallenAlly,
        long expectedXp
    )
    {
        var input = CombatFixture.Victory();
        input.DungeonLevel = 1;
        input.Floor = 1;
        input.PartySize = startingSize;
        if (hasFallenAlly)
            input.Participants[1].KnockedOut = true;
        else
            input.Participants.RemoveAt(1);

        var command = CombatResolutionDecoder.Decode(input.ToByteArray(), input.MessageId);
        var random = new Mock<IRandomNumberGenerator>(MockBehavior.Strict);
        // Level 1, floor 1 has 41 possible outcomes from 80 to 120.
        random.Setup(x => x.NextInt64(41)).Returns(20);
        var handler = new RecordCombatXpCommandHandler(
            Mock.Of<ICombatXpRollRepository>(),
            random.Object,
            Mock.Of<IClock>()
        );

        var roll = await handler.Handle(command!, TestContext.Current.CancellationToken);

        var message = CombatXp.Parser.ParseFrom(roll!.Payload);
        message.Amount.Should().Be(expectedXp);
        message.Combat.PartySize.Should().Be(startingSize);
        message.Combat.Participants.Should().ContainSingle();
    }
}
