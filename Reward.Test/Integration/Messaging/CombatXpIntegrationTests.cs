using FluentAssertions;
using Google.Protobuf;
using Leaderboard.Contracts.Collection.V1;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using Progression.Combat.V1;
using RabbitMQ.Client;
using RabbitMQ.Client.Exceptions;
using Reward.Contracts.Events.V1;
using Reward.Domain.Entities;
using Reward.Infrastructure.Messaging;
using Reward.Infrastructure.Persistence;
using Reward.Infrastructure.Persistence.Seeding;
using Reward.Test.Integration.Rewards;
using Reward.Test.TestSupport;

namespace Reward.Test.Integration.Messaging;

public sealed class CombatXpIntegrationTests(RewardGrantFixture fixture)
    : RewardGrantTestBase(fixture)
{
    [Fact]
    public async Task Victory_draws_each_enemy_once_per_run_with_verified_beneficiaries_and_context()
    {
        var token = TestContext.Current.CancellationToken;
        await using var scope = Fixture.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<RewardDbContext>();
        await DataSeeder.SeedCatalogueAsync(db, token);
        var victory = CombatFixture.Victory();
        victory.IsSimulated = false;
        victory.Participants[1].KnockedOut = true;
        victory.DefeatedMonsters.Add(new DefeatedMonster { ElementId = Guid.NewGuid().ToString() });
        victory.DefeatedMonsters.Add(
            new DefeatedMonster { ElementId = Guid.NewGuid().ToString(), IsBoss = true }
        );
        var simulated = victory.Clone();
        simulated.IsSimulated = true;
        (await RecordAsync(simulated)).Should().BeNull();
        (await GetConfirmationsAsync()).Should().BeEmpty();
        await Task.WhenAll(RecordAsync(victory), RecordAsync(victory));

        async Task<R02Record[]> GrantsAsync()
        {
            var rows = await db
                .Database.SqlQueryRaw<string>(
                    """
                    SELECT body::text AS "Value" FROM inventory_evidence WHERE kind='R02'
                    """
                )
                .ToListAsync(token);
            return rows.Select(row => CollectionRecords.ReadEvidence(row).R02).ToArray();
        }
        var first = await GrantsAsync();
        first
            .Should()
            .NotBeEmpty()
            .And.OnlyContain(g =>
                g.CombatId == victory.CombatId
                && g.HeroId == victory.Participants[0].HeroId
                && g.PlayerId == victory.Participants[0].PlayerId
                && g.Quantity > 0
                && g.CatalogVersion >= 2
            );
        first
            .Select(g => g.EnemyId)
            .Distinct()
            .Should()
            .BeEquivalentTo(victory.DefeatedMonsters.Select(m => m.ElementId));
        first.Select(g => g.SourceDetail).Distinct().Should().BeEquivalentTo(["boss", "enemy"]);
        first.Select(g => g.RewardId).Distinct().Should().HaveCount(2);
        var replay = victory.Clone();
        replay.MessageId = Guid.NewGuid().ToString();
        replay.CombatId = Guid.NewGuid().ToString();
        await RecordAsync(replay);
        (await GrantsAsync()).Should().HaveCount(first.Length);
        // A repeated seed may reuse both element IDs. The new run earns its own rewards.
        replay.RunId = Guid.NewGuid().ToString();
        replay.MessageId = Guid.NewGuid().ToString();
        replay.CombatId = Guid.NewGuid().ToString();
        await RecordAsync(replay);
        (await GrantsAsync())
            .Where(r => r.RunId == replay.RunId)
            .Select(g => g.RewardId)
            .Distinct()
            .Should()
            .HaveCount(2);
    }

    [Fact]
    public async Task Failed_XP_draw_rolls_back_even_an_already_flushed_enemy_grant()
    {
        var token = TestContext.Current.CancellationToken;
        await using var scope = Fixture.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<RewardDbContext>();
        await DataSeeder.SeedCatalogueAsync(db, token);
        var victory = CombatFixture.Victory();
        victory.IsSimulated = false;
        victory.DungeonLevel = int.MaxValue;
        victory.DefeatedMonsters.Add(new DefeatedMonster { ElementId = Guid.NewGuid().ToString() });
        await Assert.ThrowsAsync<OverflowException>(() => RecordAsync(victory));
        (
            await db
                .Database.SqlQueryRaw<int>(
                    """SELECT count(*)::int AS "Value" FROM reward_enemy_settlement"""
                )
                .SingleAsync(token)
        )
            .Should()
            .Be(0);
        (
            await db
                .Database.SqlQueryRaw<int>(
                    """SELECT count(*)::int AS "Value" FROM inventory_evidence"""
                )
                .SingleAsync(token)
        )
            .Should()
            .Be(0);
        (await GetConfirmationsAsync()).Should().BeEmpty();
        victory.DungeonLevel = 1;
        await RecordAsync(victory);
        (
            await db
                .Database.SqlQueryRaw<int>(
                    """SELECT count(*)::int AS "Value" FROM inventory_evidence WHERE kind='R02'"""
                )
                .SingleAsync(token)
        )
            .Should()
            .BePositive();
    }

    [Fact]
    public async Task ConcurrentRedelivery_PreservesTheFirstRollAndItsOriginalRoster()
    {
        var victory = CombatFixture.Victory();
        victory.PartySize = 2;
        var results = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => RecordAsync(victory)));
        results.Select(x => x!.MessageId).Distinct().Should().ContainSingle();
        var original = results[0]!;
        original.PublishedAtUtc.Should().BeNull();
        // The fixture's run has two heroes: the draw of 417..626 loses 15 %, rounded down.
        original.Amount.Should().BeInRange(354, 532);
        original.FormulaVersion.Should().Be(2);

        // A producer replay under a different delivery identity cannot change the first decision.
        var replay = CombatFixture.Victory();
        replay.CombatId = victory.CombatId;
        replay.Floor = 1;
        replay.DungeonLevel = 1;
        (await RecordAsync(replay))!.Payload.Should().Equal(original.Payload);
        (await GetRollsAsync()).Should().ContainSingle();
        var output = CombatXp.Parser.ParseFrom(original.Payload);
        output.Amount.Should().Be(original.Amount);
        output.FormulaVersion.Should().Be(original.FormulaVersion);
        output.MessageId.Should().Be(original.MessageId.ToString());
        output.Combat.ToByteArray().Should().Equal(victory.ToByteArray());
        var proof = (await GetConfirmationsAsync()).Single();
        var confirmation = CombatRewardsConfirmed.Parser.ParseFrom(proof.Payload);
        confirmation.RewardsConfirmationId.Should().Be(proof.MessageId.ToString());
        confirmation.DungeonAcceptanceId.Should().Be(victory.MessageId);
        confirmation.RunId.Should().Be(victory.RunId);
        confirmation.CombatId.Should().Be(victory.CombatId);
        confirmation.Status.Should().Be(CombatRewardStatus.RollRecorded);
        confirmation.Revision.Should().Be(1);
        proof.PublishedAt.Should().BeNull();
    }

    [Fact]
    public async Task NoBeneficiaries_IsFinalAndNeverRollsXpOnReplay()
    {
        var victory = CombatFixture.Victory();
        victory.EncounterId = Guid.NewGuid().ToString();
        foreach (var actor in victory.Participants)
        {
            actor.StateKnown = true;
            actor.KnockedOut = true;
        }

        var attempts = await Task.WhenAll(RecordAsync(victory), RecordAsync(victory));
        attempts.Should().OnlyContain(roll => roll == null);
        var original = (await GetConfirmationsAsync()).Single();
        var confirmed = CombatRewardsConfirmed.Parser.ParseFrom(original.Payload);
        confirmed.Status.Should().Be(CombatRewardStatus.NoBeneficiaries);
        confirmed.DungeonAcceptanceId.Should().Be(victory.MessageId);
        victory.Participants[0].KnockedOut = false;
        (await RecordAsync(victory)).Should().BeNull();
        (await GetConfirmationsAsync()).Single().Payload.Should().Equal(original.Payload);
        (await GetRollsAsync()).Should().BeEmpty();
    }

    [Fact]
    public async Task AFailedXpDrawAndADefeat_ProduceNoConfirmation()
    {
        var invalid = CombatFixture.Victory();
        invalid.DungeonLevel = int.MaxValue;
        await Assert.ThrowsAsync<OverflowException>(() => RecordAsync(invalid));
        var defeat = CombatFixture.Victory();
        defeat.Won = false;
        (await RecordAsync(defeat)).Should().BeNull();
        (await GetRollsAsync()).Should().BeEmpty();
        (await GetConfirmationsAsync()).Should().BeEmpty();
    }

    [Fact]
    public async Task MissingPartySize_PreservesUnknownAndUsesAllFightersForTheMalus()
    {
        var victory = CombatFixture.Victory();
        victory.Participants[1].KnockedOut = true;

        var roll = await RecordAsync(victory);
        var result = CombatXp.Parser.ParseFrom(roll!.Payload);

        result.Combat.Participants.Should().ContainSingle();
        result.Combat.PartySize.Should().Be(0);
        result.Amount.Should().BeInRange(354, 532);
        result.Combat.MessageId.Should().Be(victory.MessageId);
        result.Combat.OccurredAt.Should().Be(victory.OccurredAt);

        // A redelivery with a newer representation cannot rewrite historical evidence.
        victory.PartySize = 3;
        (await RecordAsync(victory))!.Payload.Should().Equal(roll.Payload);
    }

    [Fact]
    public async Task ASoloRun_KeepsTheWholeDraw()
    {
        var solo = CombatFixture.Victory();
        solo.Participants.RemoveAt(1);

        var roll = await RecordAsync(solo);

        roll!.Amount.Should().BeInRange(417, 626);
        roll.FormulaVersion.Should().Be(2);
    }

    [Fact]
    public async Task AGroupRunWithOneHeroLeft_StillPaysTheMalus()
    {
        var combat = CombatFixture.Victory();
        combat.PartySize = 3;
        combat.Participants.RemoveAt(1);

        var roll = await RecordAsync(combat);

        roll!.Amount.Should().BeInRange(354, 532);
        CombatXp.Parser.ParseFrom(roll.Payload).Combat.PartySize.Should().Be(3);
    }

    [Fact]
    public async Task AHeroKnockedOutEarnsNothing()
    {
        var combat = CombatFixture.Victory();
        combat.Participants[0].KnockedOut = true;
        string fallen = combat.Participants[0].HeroId;

        var roll = await RecordAsync(combat);

        CombatXp
            .Parser.ParseFrom(roll!.Payload)
            .Combat.Participants.Select(hero => hero.HeroId)
            .Should()
            .NotContain(fallen)
            .And.HaveCount(1);
    }

    [Fact]
    public async Task MultipleWinsInOneRunAndALaterLoss_LeaveBothRollsIntact()
    {
        var encounter = CombatFixture.Victory();
        encounter.Floor = 1;
        var first = await RecordAsync(encounter);
        encounter.MessageId = Guid.NewGuid().ToString();
        encounter.CombatId = Guid.NewGuid().ToString();
        encounter.Floor = 2;
        var second = await RecordAsync(encounter);
        encounter.MessageId = Guid.NewGuid().ToString();
        encounter.CombatId = Guid.NewGuid().ToString();
        encounter.Won = false;
        (await RecordAsync(encounter)).Should().BeNull();

        var rows = await GetRollsAsync();
        rows.Select(x => x.MessageId)
            .Should()
            .BeEquivalentTo([first!.MessageId, second!.MessageId]);
        rows.Should().OnlyContain(x => x.RunId == Guid.Parse(encounter.RunId));
    }

    [Fact]
    public async Task Missing_provenance_preserves_legacy_xp_and_cannot_grant_enemy_loot()
    {
        var encounter = CombatFixture.Victory();
        encounter.DefeatedMonsters.Add(
            new DefeatedMonster { ElementId = Guid.NewGuid().ToString() }
        );
        (await RecordAsync(encounter)).Should().NotBeNull();
        encounter.MessageId = Guid.NewGuid().ToString();
        encounter.CombatId = Guid.NewGuid().ToString();
        encounter.IsSimulated = false;
        encounter.Won = false;
        (await RecordAsync(encounter)).Should().BeNull();
        (await GetConfirmationsAsync()).Should().ContainSingle();
        await using var scope = Fixture.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<RewardDbContext>();
        (await db.Rewards.AnyAsync(TestContext.Current.CancellationToken)).Should().BeFalse();
    }

    [Fact]
    public async Task Worker_DrainsPendingRollsAndPublishesOnlyNewWinningCombats()
    {
        string? address = Environment.GetEnvironmentVariable("REWARD_TEST_RABBITMQ_CONNECTION");
        if (string.IsNullOrWhiteSpace(address))
        {
            Assert.Skip("Set REWARD_TEST_RABBITMQ_CONNECTION for broker verification.");
            return;
        }

        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(25));
        CancellationToken token = timeout.Token;
        var factory = new ConnectionFactory { Uri = new Uri(address) };
        await using var connection = await factory.CreateConnectionAsync(token);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: token);
        string exchange = $"combat-xp-{Guid.NewGuid():N}";
        await channel.ExchangeDeclareAsync(
            exchange,
            ExchangeType.Topic,
            autoDelete: true,
            cancellationToken: token
        );
        var rejected = await channel.QueueDeclareAsync(cancellationToken: token);
        var incoming = await channel.QueueDeclareAsync(
            queue: $"reward.combat-resolved.{Guid.NewGuid():N}",
            durable: true,
            arguments: new Dictionary<string, object?>
            {
                ["x-queue-type"] = "quorum",
                ["x-dead-letter-exchange"] = "",
                ["x-dead-letter-routing-key"] = rejected.QueueName,
            },
            exclusive: false,
            autoDelete: false,
            cancellationToken: token
        );
        var outgoing = await channel.QueueDeclareAsync(cancellationToken: token);
        await channel.QueueBindAsync(
            incoming.QueueName,
            exchange,
            CombatResolutionDecoder.RoutingKey,
            cancellationToken: token
        );
        var options = new RabbitMqOptions
        {
            HostName = factory.HostName,
            Port = factory.Port,
            UserName = factory.UserName,
            Password = factory.Password,
            VirtualHost = factory.VirtualHost,
            ConsumeCombatXp = true,
            CombatResolvedQueueName = incoming.QueueName,
            CombatXpExchangeName = exchange,
        };
        using var worker = ActivatorUtilities.CreateInstance<CombatXpWorker>(
            Fixture.Services,
            Options.Create(options)
        );
        try
        {
            var first = CombatFixture.Victory();
            var pending = await RecordAsync(first);
            await VerifyUnroutableRemainsPendingAsync(options, token);
            await channel.QueueBindAsync(
                outgoing.QueueName,
                exchange,
                CombatXpWorker.RoutingKey,
                cancellationToken: token
            );

            first.MessageId = Guid.NewGuid().ToString();
            var loss = CombatFixture.Victory();
            loss.Won = false;
            var malformed = CombatFixture.Victory();
            malformed.ClearWon();
            var simulated = CombatFixture.Victory();
            simulated.IsSimulated = true;
            simulated.DefeatedMonsters.Add(
                new DefeatedMonster { ElementId = Guid.NewGuid().ToString() }
            );
            var invalidSimulation = CombatFixture.Victory();
            invalidSimulation.IsSimulated = true;
            invalidSimulation.Participants[0].HeroId = "";
            var tooLarge = CombatFixture.Victory();
            tooLarge.DungeonLevel = int.MaxValue;
            var fresh = CombatFixture.Victory();
            fresh.PartySize = 2;
            foreach (
                var combat in new[]
                {
                    first,
                    loss,
                    simulated,
                    malformed,
                    invalidSimulation,
                    tooLarge,
                    fresh,
                }
            )
            {
                await channel.BasicPublishAsync(
                    exchange,
                    CombatResolutionDecoder.RoutingKey,
                    mandatory: true,
                    basicProperties: new BasicProperties { MessageId = combat.MessageId },
                    body: combat.ToByteArray(),
                    cancellationToken: token
                );
            }

            await worker.StartAsync(token);
            var events = await ReadEventsAsync(channel, outgoing.QueueName, token);
            events[0].ToByteArray().Should().Equal(pending!.Payload);
            events[1].Combat.ToByteArray().Should().Equal(fresh.ToByteArray());
            events[1].Amount.Should().BeInRange(354, 532);
            while ((await GetRollsAsync()).Any(x => x.PublishedAtUtc is null))
            {
                await Task.Delay(50, token);
            }
            (await GetRollsAsync()).Should().HaveCount(2);
            (await GetConfirmationsAsync()).Should().HaveCount(2);
            var rejectedIds = new List<string?>();
            while (rejectedIds.Count < 3)
            {
                var dead = await channel.BasicGetAsync(rejected.QueueName, autoAck: true, token);
                if (dead == null)
                    await Task.Delay(50, token);
                else
                    rejectedIds.Add(dead.BasicProperties.MessageId);
            }
            rejectedIds
                .Should()
                .BeEquivalentTo([
                    malformed.MessageId,
                    invalidSimulation.MessageId,
                    tooLarge.MessageId,
                ]);
            (await channel.BasicGetAsync(rejected.QueueName, autoAck: true, token))
                .Should()
                .BeNull();
        }
        finally
        {
            await worker.StopAsync(CancellationToken.None);
            await channel.QueueDeleteAsync(
                incoming.QueueName,
                cancellationToken: CancellationToken.None
            );
        }
    }

    [Fact]
    public async Task ConfirmationWorker_SendsThePersistedProofWithoutPublishingXp()
    {
        string? address = Environment.GetEnvironmentVariable("REWARD_TEST_RABBITMQ_CONNECTION");
        if (string.IsNullOrWhiteSpace(address))
        {
            Assert.Skip("Set REWARD_TEST_RABBITMQ_CONNECTION for broker verification.");
            return;
        }
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(25));
        CancellationToken token = timeout.Token;
        var factory = new ConnectionFactory { Uri = new Uri(address) };
        await using var connection = await factory.CreateConnectionAsync(token);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: token);
        string exchange = $"rewards-{Guid.NewGuid():N}";
        await channel.ExchangeDeclareAsync(
            exchange,
            ExchangeType.Topic,
            autoDelete: true,
            cancellationToken: token
        );
        var outgoing = await channel.QueueDeclareAsync(cancellationToken: token);
        await channel.QueueBindAsync(
            outgoing.QueueName,
            exchange,
            CombatConfirmationWorker.RoutingKey,
            cancellationToken: token
        );
        var options = new RabbitMqOptions
        {
            HostName = factory.HostName,
            Port = factory.Port,
            UserName = factory.UserName,
            Password = factory.Password,
            VirtualHost = factory.VirtualHost,
            PublishCombatConfirmations = true,
            CombatXpExchangeName = exchange,
        };
        await RecordAsync(CombatFixture.Victory());
        var pending = (await GetConfirmationsAsync()).Single();
        using var worker = ActivatorUtilities.CreateInstance<CombatConfirmationWorker>(
            Fixture.Services,
            Options.Create(options)
        );
        await worker.StartAsync(token);
        try
        {
            BasicGetResult? delivered;
            while (
                (delivered = await channel.BasicGetAsync(outgoing.QueueName, autoAck: true, token))
                    is null
            )
                await Task.Delay(50, token);
            delivered.BasicProperties.MessageId.Should().Be(pending.MessageId.ToString());
            delivered.BasicProperties.Persistent.Should().BeTrue();
            delivered.Body.ToArray().Should().Equal(pending.Payload);
            while ((await GetConfirmationsAsync()).Single().PublishedAt is null)
                await Task.Delay(50, token);
            (await GetRollsAsync()).Single().PublishedAtUtc.Should().BeNull();
        }
        finally
        {
            await worker.StopAsync(CancellationToken.None);
        }
    }

    private async Task VerifyUnroutableRemainsPendingAsync(
        RabbitMqOptions options,
        CancellationToken token
    )
    {
        var log = new Mock<ILogger<CombatXpWorker>>();
        using var worker = ActivatorUtilities.CreateInstance<CombatXpWorker>(
            Fixture.Services,
            Options.Create(options),
            log.Object
        );
        try
        {
            await worker.StartAsync(token);
            while (
                !log.Invocations.Any(entry =>
                    entry.Arguments.Any(x => x is PublishException { IsReturn: true })
                )
            )
            {
                await Task.Delay(50, token);
            }
            (await GetRollsAsync()).Single().PublishedAtUtc.Should().BeNull();
        }
        finally
        {
            await worker.StopAsync(CancellationToken.None);
        }
    }

    private static async Task<List<CombatXp>> ReadEventsAsync(
        IChannel channel,
        string queue,
        CancellationToken token
    )
    {
        var events = new List<CombatXp>();
        while (events.Count < 2)
        {
            var response = await channel.BasicGetAsync(queue, autoAck: true, token);
            if (response is null)
            {
                await Task.Delay(50, token);
                continue;
            }

            var result = CombatXp.Parser.ParseFrom(response.Body.Span);
            response.BasicProperties.MessageId.Should().Be(result.MessageId);
            response.BasicProperties.Persistent.Should().BeTrue();
            events.Add(result);
        }
        return events;
    }

    private async Task<CombatXpRoll?> RecordAsync(CombatResolved combat)
    {
        var command = CombatResolutionDecoder.Decode(combat.ToByteArray(), combat.MessageId)!;
        await using var scope = Fixture.Services.CreateAsyncScope();
        return await scope
            .ServiceProvider.GetRequiredService<ISender>()
            .Send<CombatXpRoll?>(command, TestContext.Current.CancellationToken);
    }

    private async Task<List<CombatRewardConfirmation>> GetConfirmationsAsync()
    {
        await using var scope = Fixture.Services.CreateAsyncScope();
        return await scope
            .ServiceProvider.GetRequiredService<RewardDbContext>()
            .CombatRewardConfirmations.AsNoTracking()
            .ToListAsync(TestContext.Current.CancellationToken);
    }

    private async Task<List<CombatXpRoll>> GetRollsAsync()
    {
        await using var scope = Fixture.Services.CreateAsyncScope();
        return await scope
            .ServiceProvider.GetRequiredService<RewardDbContext>()
            .CombatXpRolls.AsNoTracking()
            .ToListAsync(TestContext.Current.CancellationToken);
    }
}
