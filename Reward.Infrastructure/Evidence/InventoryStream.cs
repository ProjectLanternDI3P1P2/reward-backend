using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Reward.Domain.Exceptions;
using Reward.Infrastructure.Persistence;

namespace Reward.Infrastructure.Evidence;

/// <summary>One row lock serializes all facts and closure revisions for a run and hero.</summary>
public sealed class InventoryStream(RewardDbContext db, Guid? run, Guid hero)
{
    internal static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower) },
    };

    private sealed record State(Guid? Player, int Revision);

    private State? state;
    private readonly Guid transaction = Guid.NewGuid();
    public bool Closed => state?.Revision > 0;
    public bool HasOwner => state?.Player != null;

    public async Task LockAsync(Guid? player, CancellationToken token)
    {
        if (db.Database.CurrentTransaction == null)
            throw new InvalidOperationException(
                "Inventory evidence requires the command transaction."
            );
        if (run == null)
        {
            // Outside a run the equipment command already owns the inventory row lock.
            state = new State(player, 0);
            return;
        }
        await db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO inventory_run_evidence (run_id,hero_id,player_id) VALUES ({run},{hero},{player})
            ON CONFLICT (run_id,hero_id) DO UPDATE SET player_id=coalesce(inventory_run_evidence.player_id,excluded.player_id)
            """,
            token
        );
        state = await db
            .Database.SqlQuery<State>(
                $"""
                SELECT player_id AS "Player", closed_revision AS "Revision" FROM inventory_run_evidence
                WHERE run_id={run} AND hero_id={hero}
                """
            )
            .SingleAsync(token);
        if (player != null && state.Player != player)
            throw new ConsumptionIdempotencyKeyConflictException();
    }

    public Task<int> CountAsync(string kind, CancellationToken token) =>
        db
            .Database.SqlQuery<int>(
                $"""
                SELECT count(*)::int AS "Value" FROM inventory_evidence
                WHERE run_id IS NOT DISTINCT FROM {run} AND hero_id={hero} AND kind={kind}
                """
            )
            .SingleAsync(token);

    public Task MarkIncompleteAsync(CancellationToken token) =>
        db.Database.ExecuteSqlAsync(
            $"""
            UPDATE inventory_run_evidence SET complete=false WHERE run_id={run} AND hero_id={hero}
            """,
            token
        );

    public async Task AppendAsync(
        string kind,
        object record,
        DateTimeOffset at,
        CancellationToken token
    )
    {
        if (state?.Player is not { } player)
        {
            await MarkIncompleteAsync(token);
            return;
        }
        var body = JsonSerializer.SerializeToNode(record, Json)!.AsObject();
        body["event"] = kind;
        if (run.HasValue)
            body["run_id"] = run.Value;
        else if (kind != "R06")
            throw new InvalidOperationException("Only gear changes may occur outside a run.");
        body["hero_id"] = hero;
        body["player_id"] = player;
        body["occurred_at"] = at;
        await db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO inventory_evidence(id,transaction_id,run_id,hero_id,player_id,kind,occurred_at,body)
            VALUES ({Guid.NewGuid()},{transaction},{run},{hero},{player},{kind},{at},{body.ToJsonString()}::jsonb)
            """,
            token
        );
    }

    public async Task CloseAsync(int revision, DateTimeOffset at, CancellationToken token)
    {
        if (state == null || revision <= state.Revision)
            return;
        await db.Database.ExecuteSqlAsync(
            $"""
            UPDATE inventory_run_evidence s SET closed_revision={revision}, closed_at={at},
                complete=s.complete AND NOT EXISTS (
                    SELECT FROM inventory_evidence e WHERE e.hero_id=s.hero_id AND e.run_id=s.run_id
                        AND e.kind='R06' AND e.occurred_at>{at})
            WHERE run_id={run} AND hero_id={hero}
            """,
            token
        );
        state = state with { Revision = revision };
        await RefreshClosureAsync(at, token);
    }

    // Late grants, debits and corrections append a new observation, never rewrite an old one.
    public async Task RefreshClosureAsync(DateTimeOffset at, CancellationToken token)
    {
        if (!Closed || !HasOwner)
            return;
        await db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO inventory_evidence(id,transaction_id,run_id,hero_id,player_id,kind,occurred_at,body)
            SELECT gen_random_uuid(),{transaction},s.run_id,s.hero_id,s.player_id,'R13',{at},
                jsonb_strip_nulls(jsonb_build_object(
                    'event','R13','run_id',s.run_id,'hero_id',s.hero_id,'player_id',s.player_id,
                    'occurred_at',{at}::timestamptz,'revision',count(*) FILTER(WHERE kind='R13')+1,
                    'started_at',s.started_at,'ended_at',s.closed_at,
                    'exploration_use_count',count(*) FILTER(WHERE kind='R07' AND body->>'context'='exploration'),
                    'combat_use_count',count(*) FILTER(WHERE kind='R07' AND body->>'context'='combat'),
                    'refill_count',count(*) FILTER(WHERE kind='R15'),
                    'use_count',count(*) FILTER(WHERE kind='R07'),
                    'grant_line_count',count(*) FILTER(WHERE kind='R02'),
                    'gear_change_count',count(*) FILTER(WHERE kind='R06'),
                    'initial_snapshot_id',max(body->>'snapshot_id') FILTER(WHERE kind='R08'),
                    'complete',s.complete AND s.started_at IS NOT NULL AND s.started_at<=s.closed_at
                           AND count(*) FILTER(WHERE kind='R08' AND body->>'complete'='true')=1,
                    'last_use_seq',count(*) FILTER(WHERE kind='R07'),
                    'last_gear_seq',count(*) FILTER(WHERE kind='R06'),
                    'last_grant_seq',count(*) FILTER(WHERE kind='R02')))
            FROM inventory_run_evidence s LEFT JOIN inventory_evidence e USING(run_id,hero_id)
            WHERE s.run_id={run} AND s.hero_id={hero}
            GROUP BY s.run_id,s.hero_id
            """,
            token
        );
    }
}
