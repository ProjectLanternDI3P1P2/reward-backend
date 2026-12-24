using System.Text.Json;
using FluentAssertions;
using Leaderboard.Contracts.Collection.V1;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Npgsql;
using RabbitMQ.Client;
using Reward.Domain.Entities;
using Reward.Infrastructure.Evidence;
using Reward.Infrastructure.Messaging;
using Reward.Infrastructure.Persistence;
using Reward.Infrastructure.Persistence.Seeding;

namespace Reward.Test.Integration.Inventory.Grpc;

public sealed class RewardContextTests(InventoryGrpcFixture fixture)
    : InventoryGrpcTestBase(fixture)
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static async Task<JsonElement[]> ReadAsync(RewardDbContext db, string kind)
    {
        var facts = await db
            .Database.SqlQuery<string>(
                $"""
                SELECT body::text AS "Value" FROM reward_context_evidence
                WHERE kind={kind} ORDER BY catalog_version,ledger_seq
                """
            )
            .ToListAsync(Token);
        return facts.Select(body => JsonSerializer.Deserialize<JsonElement>(body)).ToArray();
    }

    private static async Task SeedAsync(RewardDbContext db)
    {
        await using var tx = await db.Database.BeginTransactionAsync(Token);
        await DataSeeder.SeedCatalogueAsync(db, Token);
        await tx.CommitAsync(Token);
    }

    [Fact]
    public async Task Catalog_covers_unseen_loot_without_counting_flasks_or_publishing_intermediate_versions()
    {
        await using var scope = Fixture.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<RewardDbContext>();
        await SeedAsync(db);
        var original = Assert.Single(await ReadAsync(db, "R09"));
        static JsonElement Item(JsonElement catalog, Guid id) =>
            catalog
                .GetProperty("items")
                .EnumerateArray()
                .Single(i => i.GetProperty("item_definition_id").GetGuid() == id);
        var itemId = ConsumableCatalogueSeed.HealthPotionId;
        original.GetProperty("version").GetString().Should().Be("2");
        original.GetProperty("valid_from").GetDateTimeOffset().Offset.Should().Be(TimeSpan.Zero);
        Item(original, itemId).GetProperty("accessible").GetBoolean().Should().BeTrue();
        Item(original, itemId).GetProperty("effect_codes")[0].GetString().Should().Be("restore_hp");
        Item(original, itemId).GetProperty("rarity_order").GetInt32().Should().Be(1);
        Item(original, itemId).GetProperty("class_codes").GetArrayLength().Should().Be(0);
        Item(original, ConsumableCatalogueSeed.LifeFlaskId)
            .GetProperty("accessible")
            .GetBoolean()
            .Should()
            .BeFalse();
        await SeedAsync(db);
        Assert.Single(await ReadAsync(db, "R09"));
        await using (var tx = await db.Database.BeginTransactionAsync(Token))
        {
            db.Add(
                new ItemClassTag
                {
                    ItemId = itemId,
                    ClassTag = new ClassTag { Id = Guid.NewGuid(), Label = "MAGE" },
                }
            );
            await db.SaveChangesAsync(Token);
            await db
                .LootTableEntries.Where(entry => entry.ItemId == itemId)
                .ExecuteDeleteAsync(Token);
            Assert.Single(await ReadAsync(db, "R09"));
            await tx.CommitAsync(Token);
        }
        var versions = await ReadAsync(db, "R09");
        versions.Should().HaveCount(2);
        Item(versions[0], itemId).GetProperty("accessible").GetBoolean().Should().BeTrue();
        Item(versions[1], itemId).GetProperty("accessible").GetBoolean().Should().BeFalse();
        Item(versions[1], itemId).GetProperty("class_codes")[0].GetString().Should().Be("mage");
        versions[1].GetProperty("version").GetString().Should().Be("3");
    }

    private static async Task<Wallet> OpenAsync(RewardDbContext db)
    {
        var wallet = new Wallet
        {
            Id = Guid.NewGuid(),
            OwnerId = Guid.NewGuid(),
            Balance = 37.42m,
            UpdatedAt = DateTimeOffset.UtcNow,
        };
        db.Add(wallet);
        await db.SaveChangesAsync(Token);
        return wallet;
    }

    private static async Task<Guid> PostAsync(
        RewardDbContext db,
        Wallet wallet,
        decimal delta,
        string? origin,
        Guid? reverse = null,
        string? key = null
    )
    {
        await using var tx = await db.Database.BeginTransactionAsync(Token);
        var entry = new WalletLedgerEntry
        {
            Id = Guid.NewGuid(),
            WalletId = wallet.Id,
            Delta = delta,
            TransactionSource = origin,
            OperationKey = key ?? Guid.NewGuid().ToString(),
            CreatedAt = DateTimeOffset.UtcNow,
            SourceId = Guid.NewGuid(),
            ReversalOf = reverse,
        };
        db.Add(entry);
        await db.SaveChangesAsync(Token);
        wallet.Balance += delta;
        await db.SaveChangesAsync(Token);
        await tx.CommitAsync(Token);
        return entry.Id;
    }

    [Fact]
    public async Task Accounting_category_does_not_replace_the_actual_gameplay_origin_or_its_actor()
    {
        await using var scope = Fixture.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<RewardDbContext>();
        var wallet = await OpenAsync(db);
        var entry = new WalletLedgerEntry
        {
            Id = Guid.NewGuid(),
            WalletId = wallet.Id,
            Delta = 2.3m,
            OperationKey = Guid.NewGuid().ToString(),
            SourceId = Guid.NewGuid(),
            OriginKind = "Boss",
            TransactionSource = "gameplay",
            HeroId = Guid.NewGuid(),
            RunId = Guid.NewGuid(),
            CombatId = Guid.NewGuid(),
            CreatedAt = DateTimeOffset.UtcNow,
        };
        wallet.Balance += entry.Delta;
        db.Add(entry);
        await db.SaveChangesAsync(Token);
        var row = (await ReadAsync(db, "R11")).Single(r =>
            r.GetProperty("kind").GetString() == "credit"
        );
        var typed = CollectionRecords.ReadContext(row.GetRawText()).R11;
        typed.OriginKind.Should().Be("boss");
        typed.TransactionSource.Should().Be("gameplay");
        typed.DeltaMinor.Should().Be(230);
        typed.HeroId.Should().Be(entry.HeroId.ToString());
        typed.CombatId.Should().Be(entry.CombatId.ToString());
        typed.RunId.Should().Be(entry.RunId.ToString());
        typed.SourceId.Should().Be(entry.SourceId.ToString());
        await Assert.ThrowsAsync<PostgresException>(() =>
            db.Database.ExecuteSqlAsync(
                $"DELETE FROM wallet_ledger_entry WHERE id={entry.Id}",
                Token
            )
        );
    }

    [Fact]
    public async Task Gear_in_a_catalogue_transaction_uses_the_effective_revision()
    {
        await using var scope = Fixture.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<RewardDbContext>();
        await SeedAsync(db);
        await using var tx = await db.Database.BeginTransactionAsync(Token);
        await db.Database.ExecuteSqlAsync(
            $"""
            UPDATE item SET level_required=level_required+1 WHERE id={ConsumableCatalogueSeed.HealthPotionId}
            """,
            Token
        );
        var run = Guid.NewGuid();
        await scope
            .ServiceProvider.GetRequiredService<Reward.Infrastructure.Evidence.InventoryBoundary>()
            .OpenAsync(run, Guid.NewGuid(), Guid.NewGuid(), DateTimeOffset.UtcNow, "mage", Token);
        await tx.CommitAsync(Token);
        var row = await db
            .Database.SqlQuery<string>(
                $"""
                SELECT body::text AS "Value" FROM inventory_evidence WHERE run_id={run} AND kind='R08'
                """
            )
            .SingleAsync(Token);
        CollectionRecords.ReadEvidence(row).R08.CatalogVersion.Should().Be(3);
        (await ReadAsync(db, "R09")).Should().HaveCount(2);
    }

    [Fact]
    public async Task Ledger_separates_holds_transfers_credits_spending_and_compensation()
    {
        await using var scope = Fixture.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<RewardDbContext>();
        var wallet = await OpenAsync(db);
        var hold = new WalletHold
        {
            Id = Guid.NewGuid(),
            WalletId = wallet.Id,
            Amount = 10.12m,
            HoldKey = "trade-hold",
            Status = "HELD",
            Trade = new Trade
            {
                Id = Guid.NewGuid(),
                InitiatorId = wallet.OwnerId,
                CounterpartyId = Guid.NewGuid(),
                Status = "PENDING",
            },
        };
        db.Add(hold);
        await db.SaveChangesAsync(Token);
        hold.Status = "RELEASED";
        await db.SaveChangesAsync(Token);
        await PostAsync(db, wallet, 5m, "transfer");
        var income = await PostAsync(db, wallet, 7.15m, "gameplay");
        var debit = await PostAsync(db, wallet, -3.01m, "purchase");
        await PostAsync(db, wallet, 3.01m, null, debit);
        await PostAsync(db, wallet, 20m, null);
        var rows = await ReadAsync(db, "R11");
        rows.Select(r => r.GetProperty("kind").GetString())
            .Should()
            .Equal("opening", "hold", "release", "credit", "credit", "debit", "reversal", "credit");
        rows.Select(r => r.GetProperty("ledger_seq").GetInt32())
            .Should()
            .Equal(Enumerable.Range(1, 8));
        rows.Select(r => r.GetProperty("delta_minor").GetInt64())
            .Should()
            .Equal(0, 0, 0, 500, 715, -301, 301, 2000);
        rows.Select(r => r.GetProperty("balance_after_minor").GetInt64())
            .Should()
            .Equal(3742, 3742, 3742, 4242, 4957, 4656, 4957, 6957);
        rows.Select(r => r.GetProperty("held_after_minor").GetInt64())
            .Should()
            .Equal(0, 1012, 0, 0, 0, 0, 0, 0);
        rows.Select(r => r.GetProperty("transaction_source").GetString())
            .Should()
            .Equal(
                "opening",
                "reservation",
                "reservation",
                "transfer",
                "gameplay",
                "purchase",
                "reversal",
                "unknown"
            );
        rows.Select(r => r.GetProperty("transaction_id").GetGuid()).Should().OnlyHaveUniqueItems();
        rows[4].GetProperty("transaction_id").GetGuid().Should().Be(income);
        rows[6].GetProperty("reversal_of").GetGuid().Should().Be(debit);
        rows[0].GetProperty("owner_kind").GetString().Should().Be("player");
        rows[0].GetProperty("owner_id").GetGuid().Should().Be(wallet.OwnerId);
        rows[0].GetProperty("scale").GetInt32().Should().Be(2);
        rows[0].GetProperty("currency").GetString().Should().Be("gold");
    }

    [Fact]
    public async Task Mismatched_balance_or_reused_operation_rolls_back_without_publishing_a_fact()
    {
        await using var scope = Fixture.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<RewardDbContext>();
        var wallet = await OpenAsync(db);
        await PostAsync(db, wallet, 1m, "gameplay", key: "once");
        await Assert.ThrowsAsync<DbUpdateException>(() =>
            PostAsync(db, wallet, 1m, "gameplay", key: "once")
        );
        db.ChangeTracker.Clear();
        await using (var tx = await db.Database.BeginTransactionAsync(Token))
        {
            await db.Database.ExecuteSqlAsync(
                $"UPDATE wallet SET balance=999 WHERE id={wallet.Id}",
                Token
            );
            await Assert.ThrowsAsync<PostgresException>(() => tx.CommitAsync(Token));
        }
        (await ReadAsync(db, "R11")).Should().HaveCount(2);
        (await db.Wallets.SingleAsync(Token)).Balance.Should().Be(38.42m);
    }

    [Fact]
    public async Task Upgrade_observes_existing_balance_and_active_holds_without_synthesizing_earnings()
    {
        await using var database = await TestDatabase.CreateAsync("reward_test_upgrade_context");
        await using var db = new RewardDbContext(
            new DbContextOptionsBuilder<RewardDbContext>()
                .UseNpgsql(database.ConnectionString)
                .Options
        );
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync("20261224015500_InventoryEvidence", Token);
        var wallet = await OpenAsync(db);
        await db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO wallet_hold(id,wallet_id,amount,status,hold_key,created_at,updated_at)
            VALUES (gen_random_uuid(),{wallet.Id},1.20,'HELD','initial',now(),now());
            INSERT INTO wallet_ledger_entry(id,wallet_id,delta,operation_key,created_at)
            VALUES (gen_random_uuid(),{wallet.Id},37.42,'past',now());
            """,
            Token
        );
        await migrator.MigrateAsync(cancellationToken: Token);
        var opening = Assert.Single(await ReadAsync(db, "R11"));
        opening.GetProperty("kind").GetString().Should().Be("opening");
        opening.GetProperty("balance_after_minor").GetInt64().Should().Be(3742);
        opening.GetProperty("held_after_minor").GetInt64().Should().Be(120);
        opening.GetProperty("delta_minor").GetInt64().Should().Be(0);
    }

    [Fact]
    public async Task Concurrent_posts_are_serialized_by_wallet_and_publish_the_exact_running_total()
    {
        await using var scope = Fixture.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<RewardDbContext>();
        var wallet = await OpenAsync(db);
        async Task CreditAsync()
        {
            await using var ownScope = Fixture.Services.CreateAsyncScope();
            var ownDb = ownScope.ServiceProvider.GetRequiredService<RewardDbContext>();
            var id = Guid.NewGuid();
            await using var tx = await ownDb.Database.BeginTransactionAsync(Token);
            await ownDb.Database.ExecuteSqlAsync(
                $"""
                UPDATE wallet SET balance=balance+1 WHERE id={wallet.Id};
                INSERT INTO wallet_ledger_entry(id,wallet_id,delta,operation_key,created_at,transaction_source)
                VALUES ({id},{wallet.Id},1,{id.ToString()},now(),'gameplay');
                """,
                Token
            );
            await tx.CommitAsync(Token);
        }
        await Task.WhenAll(CreditAsync(), CreditAsync(), CreditAsync());
        var rows = await ReadAsync(db, "R11");
        rows.Select(r => r.GetProperty("ledger_seq").GetInt32()).Should().Equal(1, 2, 3, 4);
        rows.Select(r => r.GetProperty("balance_after_minor").GetInt64())
            .Should()
            .Equal(3742, 3842, 3942, 4042);
        await using var invalid = await db.Database.BeginTransactionAsync(Token);
        await db.Database.ExecuteSqlAsync(
            $"UPDATE wallet_ledger_entry SET delta=2000 WHERE wallet_id={wallet.Id}",
            Token
        );
        await Assert.ThrowsAsync<PostgresException>(() => invalid.CommitAsync(Token));
    }

    [Fact]
    public async Task Broker_delivers_the_frozen_catalog_and_wallet_entries_without_an_inventory_or_run()
    {
        string? address = Environment.GetEnvironmentVariable("REWARD_TEST_RABBITMQ_CONNECTION");
        if (string.IsNullOrWhiteSpace(address))
        {
            Assert.Skip("Set REWARD_TEST_RABBITMQ_CONNECTION for broker verification.");
            return;
        }
        await using var scope = Fixture.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<RewardDbContext>();
        await SeedAsync(db);
        var wallet = await OpenAsync(db);
        await PostAsync(db, wallet, 2.50m, "gameplay");
        var ids = await db
            .Database.SqlQueryRaw<Guid>("""SELECT id AS "Value" FROM reward_context_evidence""")
            .ToListAsync(Token);
        ids.Should().HaveCount(3);

        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var token = limit.Token;
        var factory = new ConnectionFactory { Uri = new Uri(address) };
        await using var connection = await factory.CreateConnectionAsync(token);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: token);
        var exchange = $"reward-context-{Guid.NewGuid():N}";
        await channel.ExchangeDeclareAsync(
            exchange,
            ExchangeType.Topic,
            autoDelete: true,
            cancellationToken: token
        );
        var output = await channel.QueueDeclareAsync(cancellationToken: token);
        var config = Options.Create(
            new RabbitMqOptions
            {
                HostName = factory.HostName,
                Port = factory.Port,
                UserName = factory.UserName,
                Password = factory.Password,
                VirtualHost = factory.VirtualHost,
                ExchangeName = exchange,
                PublishContextFacts = true,
            }
        );
        using var worker = ActivatorUtilities.CreateInstance<InventoryEvidenceWorker>(
            Fixture.Services,
            config
        );
        await worker.StartAsync(token);
        try
        {
            // No binding yet. A mandatory, unroutable publication must keep
            // the same pending row and its identifiers for the next attempt.
            while (
                !await db
                    .Database.SqlQueryRaw<bool>(
                        """SELECT EXISTS(SELECT FROM reward_context_evidence WHERE attempts>0 AND published_at IS NULL) AS "Value" """
                    )
                    .SingleAsync(token)
            )
                await Task.Delay(25, token);
            await channel.QueueBindAsync(
                output.QueueName,
                exchange,
                "rewards.#",
                cancellationToken: token
            );
            while (ids.Count > 0)
            {
                var delivery = await channel.BasicGetAsync(output.QueueName, true, token);
                if (delivery == null)
                {
                    await Task.Delay(50, token);
                    continue;
                }
                var msg = GameEventEnvelope.Parser.ParseFrom(delivery.Body.Span);
                msg.MessageId.Should().Be(delivery.BasicProperties.MessageId);
                ids.Remove(Guid.Parse(msg.MessageId)).Should().BeTrue();
                msg.ProducerSquad.Should().Be(ProducerSquad.Rewards);
                msg.HasCorrelationId.Should().BeTrue();
                msg.TypedEvidence.Should().BeNull();
                if (msg.TypedContext.R09 != null)
                    delivery.RoutingKey.Should().Be("rewards.item-catalog-published.v1");
                else
                {
                    delivery.RoutingKey.Should().Be("rewards.wallet-entry-posted.v1");
                    msg.TransactionId.Should().Be(msg.TypedContext.R11.TransactionId);
                    msg.CorrelationId.Should().Be(wallet.Id.ToString());
                }
            }
            while (
                await db
                    .Database.SqlQueryRaw<bool>(
                        """SELECT EXISTS(SELECT FROM reward_context_evidence WHERE published_at IS NULL) AS "Value" """
                    )
                    .SingleAsync(token)
            )
                await Task.Delay(25, token);
        }
        finally
        {
            await worker.StopAsync(CancellationToken.None);
        }
    }
}
