using Microsoft.EntityFrameworkCore;
using Reward.Domain.Entities;
using Reward.Domain.Exceptions;
using Reward.Domain.Services;
using Reward.Infrastructure.Persistence;

namespace Reward.Infrastructure.Evidence;

/// <summary>Dungeon's RPC and its durable run events share one idempotent boundary.</summary>
public sealed class InventoryBoundary(RewardDbContext db, InventoryJournal journal, IClock clock)
{
    internal static async Task EnsureBagAsync(
        RewardDbContext db,
        Guid hero,
        DateTimeOffset now,
        CancellationToken token
    )
    {
        await db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO inventory(id,hero_id,item_capacity,potion_capacity,created_at,updated_at)
            VALUES (gen_random_uuid(),{hero},{Inventory.MaximumItemSlots},{Inventory.MaximumPotionSlots},{now},{now})
            ON CONFLICT (hero_id) DO NOTHING;
            SELECT id FROM inventory WHERE hero_id={hero} FOR UPDATE
            """,
            token
        );
    }

    // The latest known start wins, even when a previous run's closing event arrives late.
    internal static Task<Guid?> ActiveRunAsync(
        RewardDbContext db,
        Guid hero,
        CancellationToken token
    ) =>
        db
            .Database.SqlQuery<Guid?>(
                $"""
                SELECT CASE WHEN closed_revision=0 THEN run_id END AS "Value"
                FROM inventory_run_evidence WHERE hero_id={hero} AND started_at IS NOT NULL
                ORDER BY started_at DESC,run_id DESC LIMIT 1
                """
            )
            .SingleOrDefaultAsync(token);

    internal static async Task<bool> AcceptsAsync(
        RewardDbContext db,
        Guid hero,
        Guid run,
        CancellationToken token
    )
    {
        var active = await ActiveRunAsync(db, hero, token);
        if (active.HasValue)
            return active.Value == run;
        // Legacy requests and the first call before D01 can arrive without a known session.
        return !await db
            .Database.SqlQuery<bool>(
                $"""
                SELECT EXISTS (SELECT FROM inventory_run_evidence WHERE hero_id={hero} AND run_id={run}
                    AND (closed_revision>0 OR started_at IS NOT NULL)) AS "Value"
                """
            )
            .SingleAsync(token);
    }

    public async Task<bool> OpenAsync(
        Guid run,
        Guid hero,
        Guid player,
        DateTimeOffset started,
        string? classCode,
        CancellationToken token
    )
    {
        await using var tx =
            db.Database.CurrentTransaction == null
                ? await db.Database.BeginTransactionAsync(token)
                : null;
        await EnsureBagAsync(db, hero, clock.UtcNow, token);
        var stream = new InventoryStream(db, run, hero);
        await stream.LockAsync(player, token);
        int opened = await db.Database.ExecuteSqlAsync(
            $"""
            UPDATE inventory_run_evidence SET started_at={started}
            WHERE run_id={run} AND hero_id={hero} AND started_at IS NULL
            """,
            token
        );
        if (opened > 0)
        {
            // A capture delayed past a gear change cannot establish the opening state.
            bool changed = await db
                .Database.SqlQuery<bool>(
                    $"""
                    SELECT EXISTS (SELECT FROM inventory_evidence WHERE hero_id={hero}
                        AND kind='R06' AND occurred_at>={started}) AS "Value"
                    """
                )
                .SingleAsync(token);
            if (await stream.CountAsync("R08", token) == 0)
                await journal.SnapshotAsync(
                    stream,
                    hero,
                    classCode,
                    started,
                    !changed && !stream.Closed,
                    token
                );
            if (changed || stream.Closed)
                await stream.MarkIncompleteAsync(token);
            await stream.RefreshClosureAsync(clock.UtcNow, token);
        }
        if (tx != null)
            await tx.CommitAsync(token);
        return opened > 0 && !stream.Closed;
    }

    public async Task<bool> CloseAsync(
        Guid run,
        Guid hero,
        Guid? player,
        DateTimeOffset ended,
        int revision,
        CancellationToken token
    )
    {
        await using var tx =
            db.Database.CurrentTransaction == null
                ? await db.Database.BeginTransactionAsync(token)
                : null;
        await db.Database.ExecuteSqlAsync(
            $"SELECT id FROM inventory WHERE hero_id={hero} FOR UPDATE",
            token
        );
        var stream = new InventoryStream(db, run, hero);
        await stream.LockAsync(player, token);
        bool first = !stream.Closed;
        await stream.CloseAsync(revision, ended, token);
        if (tx != null)
            await tx.CommitAsync(token);
        return first;
    }
}
