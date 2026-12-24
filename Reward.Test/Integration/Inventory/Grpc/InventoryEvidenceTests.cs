using System.Text.Json;
using FluentAssertions;
using Google.Protobuf;
using Grpc.Core;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using Reward.Application.Features.InventoryUseCase.UnequipItem;
using Reward.Contracts.V1;
using Reward.Domain.Entities;
using Reward.Infrastructure.Evidence;
using Reward.Infrastructure.Evidence.Wire;
using Reward.Infrastructure.Messaging;
using Reward.Infrastructure.Persistence;
using Reward.Infrastructure.Persistence.Seeding;

namespace Reward.Test.Integration.Inventory.Grpc;

public sealed class InventoryEvidenceTests(InventoryGrpcFixture fixture)
    : InventoryGrpcTestBase(fixture)
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;
    private static string Hero => CombatInventorySeed.HeroId.ToString();
    private readonly string run = Guid.NewGuid().ToString();
    private readonly string player = Guid.NewGuid().ToString();

    private async Task<Guid> StartAsync()
    {
        await using var scope = Fixture.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<RewardDbContext>();
        await DataSeeder.SeedAsync(db, Token);
        var request = new RefillRunFlasksRequest
        {
            HeroId = Hero,
            RunId = run,
            PlayerId = player,
            ClassCode = "warrior",
        };
        var client = Fixture.CreateClient();
        (await client.RefillRunFlasksAsync(request, cancellationToken: Token))
            .Refilled.Should()
            .BeTrue();
        (await client.RefillRunFlasksAsync(request, cancellationToken: Token))
            .Refilled.Should()
            .BeFalse();
        return await db
            .ItemInstances.Where(i =>
                i.ItemId == Flasks.LifeFlaskId && i.Inventory.HeroId == CombatInventorySeed.HeroId
            )
            .Select(i => i.Id)
            .SingleAsync(Token);
    }

    private async Task<List<JsonElement>> FactsAsync(string kind)
    {
        await using var scope = Fixture.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<RewardDbContext>();
        var rows = await db
            .Database.SqlQuery<string>(
                $"""
                SELECT body::text AS "Value" FROM inventory_evidence WHERE run_id={Guid.Parse(run)}
                  AND kind={kind} ORDER BY occurred_at
                """
            )
            .ToListAsync(Token);
        return rows.Select(s => JsonSerializer.Deserialize<JsonElement>(s)).ToList();
    }

    private UseRunConsumableRequest Drink(Guid flask) =>
        new()
        {
            HeroId = Hero,
            RunId = run,
            PlayerId = player,
            ItemInstanceId = flask.ToString(),
            IdempotencyKey = Guid.NewGuid().ToString(),
            UseId = Guid.NewGuid().ToString(),
            UsefulEffects = { ConsumableEffectCode.ConsumableEffectRestoreHp },
        };

    [Fact]
    public async Task Starting_empty_and_no_potion_capacity_are_distinct_from_a_missing_snapshot()
    {
        await using var scope = Fixture.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<RewardDbContext>();
        await DataSeeder.SeedAsync(db, Token);
        await db
            .Inventories.Where(i => i.HeroId == CombatInventorySeed.HeroId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(i => i.PotionCapacity, 1), Token);
        var client = Fixture.CreateClient();
        var request = new RefillRunFlasksRequest
        {
            HeroId = Hero,
            RunId = run,
            PlayerId = player,
            ClassCode = "mage",
        };
        (await client.RefillRunFlasksAsync(request, cancellationToken: Token))
            .Refilled.Should()
            .BeTrue();
        var stacks = (await FactsAsync("R15"))
            .Single()
            .GetProperty("stacks")
            .EnumerateArray()
            .ToArray();
        stacks
            .Should()
            .HaveCount(2)
            .And.OnlyContain(s =>
                s.GetProperty("status").GetString() == "no_space"
                && s.GetProperty("before").GetInt32() == 0
                && s.GetProperty("after").GetInt32() == 0
            );
        request.HeroId = Guid.NewGuid().ToString();
        request.PlayerId = Guid.NewGuid().ToString();
        (await client.RefillRunFlasksAsync(request, cancellationToken: Token))
            .Refilled.Should()
            .BeTrue();
        var initial = (await FactsAsync("R08")).Single(x =>
            x.GetProperty("hero_id").GetString() == request.HeroId
        );
        initial.GetProperty("complete").GetBoolean().Should().BeTrue();
        initial.GetProperty("allowed_slots").GetArrayLength().Should().Be(5);
        foreach (var slot in initial.GetProperty("slots").EnumerateArray())
            slot.TryGetProperty("instance_id", out _).Should().BeFalse();
    }

    [Fact]
    public async Task Refill_snapshot_and_exploration_use_are_frozen_across_retries()
    {
        var flask = await StartAsync();
        var initial = (await FactsAsync("R08")).Single();
        initial.GetProperty("class_code").GetString().Should().Be("warrior");
        initial.GetProperty("catalog_version").GetInt64().Should().BeGreaterThan(1);
        initial.GetProperty("slots").GetArrayLength().Should().Be(5);
        var stack = (await FactsAsync("R15")).Single().GetProperty("stacks")[0];
        stack.GetProperty("after").GetInt32().Should().Be(4);
        (await FactsAsync("R02")).Should().BeEmpty();

        var client = Fixture.CreateClient();
        var stale = Drink(flask);
        stale.RunId = Guid.NewGuid().ToString();
        await Assert.ThrowsAsync<RpcException>(() =>
            client.UseRunConsumableAsync(stale, cancellationToken: Token).ResponseAsync
        );
        var incomplete = Drink(flask);
        incomplete.ClearPlayerId();
        await Assert.ThrowsAsync<RpcException>(() =>
            client.UseRunConsumableAsync(incomplete, cancellationToken: Token).ResponseAsync
        );
        var request = Drink(flask);
        var replies = await Task.WhenAll(
            Enumerable
                .Range(0, 2)
                .Select(_ =>
                    client.UseRunConsumableAsync(request, cancellationToken: Token).ResponseAsync
                )
        );
        replies.Should().ContainSingle(x => !x.AlreadyUsed);
        replies[1].AppliedAt.Should().Be(replies[0].AppliedAt);
        request.IdempotencyKey = "caller-rotated-key";
        var replay = await client.UseRunConsumableAsync(request, cancellationToken: Token);
        replay.AlreadyUsed.Should().BeTrue();
        replay.Effects.Should().BeEquivalentTo(replies[0].Effects);
        replay.UseId.Should().Be(request.UseId);
        replay.RemainingQuantity.Should().Be(3);
        request.RunId = Guid.NewGuid().ToString();
        await Assert.ThrowsAsync<RpcException>(() =>
            client.UseRunConsumableAsync(request, cancellationToken: Token).ResponseAsync
        );
        for (int i = 0; i < 3; i++)
            await client.UseRunConsumableAsync(Drink(flask), cancellationToken: Token);
        await Assert.ThrowsAsync<RpcException>(() =>
            client.UseRunConsumableAsync(Drink(flask), cancellationToken: Token).ResponseAsync
        );
        var uses = await FactsAsync("R07");
        uses.Select(x => x.GetProperty("use_seq").GetInt32()).Should().Equal(1, 2, 3, 4);
        uses.Sum(x => x.GetProperty("quantity").GetInt32()).Should().Be(4);
        uses.Last().GetProperty("remaining_quantity").GetInt32().Should().Be(0);
        uses.Last().GetProperty("is_flask").GetBoolean().Should().BeTrue();
    }

    [Fact]
    public async Task Combat_usage_is_scoped_to_the_original_action_and_shares_the_run_sequence()
    {
        var flask = await StartAsync();
        await Fixture.CreateClient().UseRunConsumableAsync(Drink(flask), cancellationToken: Token);
        var client = Fixture.CreateCombatClient();
        var snapshot = await client.GetCombatInventorySnapshotAsync(
            new GetCombatInventorySnapshotRequest { HeroId = Hero, RunId = run },
            cancellationToken: Token
        );
        var id = Guid.NewGuid().ToString();
        var command = new ConsumeCombatConsumableRequest
        {
            HeroId = Hero,
            RunId = run,
            PlayerId = player,
            UseId = id,
            ActionId = id,
            IdempotencyKey = id,
            RunItemId = snapshot
                .Consumables.Single(x => x.ItemId == Flasks.LifeFlaskId.ToString())
                .RunItemId,
            CombatId = Guid.NewGuid().ToString(),
        };
        var first = await client.ConsumeCombatConsumableAsync(command, cancellationToken: Token);
        var second = await client.ConsumeCombatConsumableAsync(command, cancellationToken: Token);
        second.Should().Be(first);
        second.AppliedAt.Should().NotBeNull();
        second.UseId.Should().Be(id);
        command.ActionId = Guid.NewGuid().ToString();
        await Assert.ThrowsAsync<RpcException>(() =>
            client.ConsumeCombatConsumableAsync(command, cancellationToken: Token).ResponseAsync
        );
        var rows = await FactsAsync("R07");
        rows.Should().HaveCount(2);
        var combat = rows.Last();
        combat.GetProperty("combat_id").GetString().Should().Be(command.CombatId);
        combat.GetProperty("action_id").GetString().Should().Be(id);
        combat.GetProperty("use_seq").GetInt32().Should().Be(2);
    }

    [Fact]
    public async Task Outbox_publishes_zero_then_corrects_after_a_late_debit_and_keeps_leavers()
    {
        string? address = Environment.GetEnvironmentVariable("REWARD_TEST_RABBITMQ_CONNECTION");
        if (string.IsNullOrWhiteSpace(address))
        {
            Assert.Skip("Set REWARD_TEST_RABBITMQ_CONNECTION for broker verification.");
            return;
        }
        var flask = await StartAsync();
        await using (var gear = Fixture.Services.CreateAsyncScope())
            await gear
                .ServiceProvider.GetRequiredService<ISender>()
                .Send(
                    new UnequipItemCommand(
                        CombatInventorySeed.HeroId,
                        CombatInventorySeed.WeaponInstanceId
                    ),
                    Token
                );
        var change = (await FactsAsync("R06")).Single();
        change.GetProperty("equipment_seq").GetInt32().Should().Be(1);
        change.GetProperty("is_weapon").GetBoolean().Should().BeTrue();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(25));
        var token = timeout.Token;
        var factory = new ConnectionFactory { Uri = new Uri(address) };
        await using var connection = await factory.CreateConnectionAsync(token);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: token);
        var exchange = $"inventory-facts-{Guid.NewGuid():N}";
        await channel.ExchangeDeclareAsync(
            exchange,
            ExchangeType.Topic,
            autoDelete: true,
            cancellationToken: token
        );
        var input = await channel.QueueDeclareAsync(
            $"inventory-closures-{Guid.NewGuid():N}",
            durable: true,
            exclusive: false,
            autoDelete: true,
            cancellationToken: token
        );
        var output = await channel.QueueDeclareAsync(cancellationToken: token);
        await channel.QueueBindAsync(
            input.QueueName,
            exchange,
            InventoryEvidenceWorker.ClosureKey,
            cancellationToken: token
        );
        await channel.QueueBindAsync(
            output.QueueName,
            exchange,
            InventoryEvidenceWorker.RoutingKey,
            cancellationToken: token
        );
        var options = Options.Create(
            new RabbitMqOptions
            {
                HostName = factory.HostName,
                Port = factory.Port,
                UserName = factory.UserName,
                Password = factory.Password,
                VirtualHost = factory.VirtualHost,
                ExchangeName = exchange,
                PublishInventoryFacts = true,
                ConsumeRunClosures = true,
                RunClosureQueueName = input.QueueName,
            }
        );
        using var worker = ActivatorUtilities.CreateInstance<InventoryEvidenceWorker>(
            Fixture.Services,
            options
        );
        await worker.StartAsync(token);
        try
        {
            var finisher = Guid.NewGuid().ToString();
            var end = new GameEventEnvelope
            {
                EnvelopeVersion = 1,
                EventVersion = 1,
                MessageId = Guid.NewGuid().ToString(),
                ProducerSquad = 1,
                TransactionId = run,
                OccurredAt = Google.Protobuf.WellKnownTypes.Timestamp.FromDateTimeOffset(
                    DateTimeOffset.UtcNow
                ),
                EventType = "dungeon.dungeon-run-ended",
                DungeonRunEnded = new DungeonRunEnded
                {
                    DungeonId = run,
                    CompletionRevision = 1,
                    Complete = true,
                    Participants =
                    {
                        new Actor { HeroId = finisher, PlayerId = Guid.NewGuid().ToString() },
                    },
                    Evidence =
                    {
                        new FinalHero { HeroId = finisher },
                        new FinalHero { HeroId = Hero },
                    },
                },
            };
            // Permanent errors must be rejected without blocking a valid end behind them.
            await channel.BasicPublishAsync(
                exchange,
                InventoryEvidenceWorker.ClosureKey,
                mandatory: true,
                basicProperties: new BasicProperties { MessageId = end.MessageId },
                body: new byte[] { 255 },
                cancellationToken: token
            );
            var conflict = end.Clone();
            conflict.DungeonRunEnded.Participants.Add(
                new Actor { HeroId = Hero, PlayerId = Guid.NewGuid().ToString() }
            );
            await channel.BasicPublishAsync(
                exchange,
                InventoryEvidenceWorker.ClosureKey,
                mandatory: true,
                basicProperties: new BasicProperties { MessageId = end.MessageId },
                body: conflict.ToByteArray(),
                cancellationToken: token
            );
            for (int i = 0; i < 2; i++)
                await channel.BasicPublishAsync(
                    exchange,
                    InventoryEvidenceWorker.ClosureKey,
                    mandatory: true,
                    basicProperties: new BasicProperties { MessageId = end.MessageId },
                    body: end.ToByteArray(),
                    cancellationToken: token
                );
            var zero = await ReadClosureAsync(channel, output.QueueName, 1, token);
            zero.GetProperty("use_count").GetInt32().Should().Be(0);
            zero.GetProperty("gear_change_count").GetInt32().Should().Be(1);
            zero.GetProperty("complete").GetBoolean().Should().BeTrue();
            await Fixture
                .CreateClient()
                .UseRunConsumableAsync(Drink(flask), cancellationToken: token);
            var late = await ReadClosureAsync(channel, output.QueueName, 2, token);
            late.GetProperty("use_count").GetInt32().Should().Be(1);
            late.GetProperty("last_use_seq").GetInt32().Should().Be(1);
            (await FactsAsync("R13")).Should().HaveCount(3);
        }
        finally
        {
            await worker.StopAsync(CancellationToken.None);
        }
    }

    private static async Task<JsonElement> ReadClosureAsync(
        IChannel channel,
        string queue,
        int revision,
        CancellationToken token
    )
    {
        JsonElement? closure = null;
        bool usageFound = false;
        while (true)
        {
            var delivery = await channel.BasicGetAsync(queue, true, token);
            if (delivery == null)
            {
                await Task.Delay(50, token);
                continue;
            }
            var eventMessage = GameEventEnvelope.Parser.ParseFrom(delivery.Body.Span);
            eventMessage.MessageId.Should().Be(delivery.BasicProperties.MessageId);
            eventMessage.ProducerSquad.Should().Be(4);
            var row = JsonSerializer.Deserialize<JsonElement>(
                eventMessage.EvidenceBatch.RecordsJson
            )[0];
            var kind = row.GetProperty("event").GetString();
            if (eventMessage.EvidenceBatch.HeroId != Hero)
                continue;
            if (kind == "R07")
                usageFound = true;
            if (kind == "R13" && row.GetProperty("revision").GetInt32() == revision)
                closure = row;
            if (closure.HasValue && (revision == 1 || usageFound))
                return closure.Value;
        }
    }
}
