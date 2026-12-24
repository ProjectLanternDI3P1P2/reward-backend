using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Reward.Application.Features.InventoryUseCase.CaptureCombatInventorySnapshot;
using Reward.Application.Features.InventoryUseCase.ConsumeCombatConsumable;
using Reward.Application.Features.InventoryUseCase.ConsumeConsumable;
using Reward.Application.Messaging;
using Reward.Contracts.Events.V1;
using Reward.Domain.Entities;
using Reward.Domain.Exceptions;
using Reward.Infrastructure.Persistence;

namespace Reward.Infrastructure.Evidence;

internal sealed record InventoryDebit(
    Guid Run,
    Guid Hero,
    Guid Player,
    Guid ItemRef,
    Guid UseId,
    Guid? Combat,
    string Key
)
{
    public static InventoryDebit? From(object request) =>
        request switch
        {
            ConsumeConsumableCommand { RunId: { } run, UseId: { } id, PlayerId: { } player } c =>
                new(run, c.HeroId, player, c.ItemInstanceId, id, null, c.IdempotencyKey),
            ConsumeCombatConsumableCommand
            {
                CombatId: { } combat,
                UseId: { } id,
                PlayerId: { } player
            } c => new(c.RunId, c.HeroId, player, c.RunItemId, id, combat, c.IdempotencyKey),
            _ => null,
        };

    private sealed record Receipt(
        Guid UseId,
        Guid Run,
        Guid Hero,
        Guid Player,
        Guid ItemRef,
        Guid? Combat,
        int Remaining,
        DateTimeOffset AppliedAt,
        string Effects
    );

    // use_id is common to Combat and exploration. The legacy key remains an independent fence.
    public async Task<object?> ReplayAsync(RewardDbContext db, CancellationToken token)
    {
        await db.Database.ExecuteSqlAsync(
            $"""
            SELECT pg_advisory_xact_lock(hashtextextended({UseId.ToString()},7311));
            SELECT pg_advisory_xact_lock(hashtextextended({Key},7312));
            """,
            token
        );
        var receipts = await db
            .Database.SqlQuery<Receipt>(
                $"""
                SELECT use_id AS "UseId",run_id AS "Run",hero_id AS "Hero",player_id AS "Player",
                       item_ref AS "ItemRef",combat_id AS "Combat",remaining AS "Remaining",
                       applied_at AS "AppliedAt",effects::text AS "Effects"
                FROM inventory_use_receipts WHERE use_id={UseId} OR key={Key}
                """
            )
            .ToListAsync(token);
        if (receipts.Count == 0)
            return null;
        var prior = receipts[0];
        if (
            receipts.Count != 1
            || prior.UseId != UseId
            || prior.Hero != Hero
            || prior.Player != Player
            || prior.ItemRef != ItemRef
            || prior.Run != Run
            || prior.Combat != Combat
        )
            throw new ConsumptionIdempotencyKeyConflictException();
        return Combat.HasValue
            ? new ConsumeCombatConsumableResult(
                ItemRef,
                prior.Remaining,
                true,
                UseId,
                prior.AppliedAt
            )
            : new ConsumeConsumableResult(
                ItemRef,
                prior.Remaining,
                true,
                JsonSerializer.Deserialize<ConsumableEffectView[]>(
                    prior.Effects,
                    InventoryStream.Json
                )!,
                UseId,
                prior.AppliedAt
            );
    }

    public async Task<object> RecordAsync(
        RewardDbContext db,
        object result,
        CancellationToken token
    )
    {
        // Only a new successful bag debit creates a fact. Never attribute a legacy key to a new use.
        if (
            result
            is ConsumeConsumableResult { AlreadyConsumed: true }
                or ConsumeCombatConsumableResult { AlreadyConsumed: true }
        )
            throw new ConsumptionIdempotencyKeyConflictException();
        // An old command without a receipt must not spend a unit from the next run's bag.
        var bag = db.Inventories.Local.Single(i => i.HeroId == Hero);
        if (bag.FlasksRunId is { } current && current != Run)
            throw new RunInventorySessionNotFoundException(Hero, Run);
        var outbox = db
            .ChangeTracker.Entries<OutboxMessage>()
            .Single(e =>
                e.State == EntityState.Added
                && e.Entity.Type == InventoryOutboxMessages.ItemConsumedEventType
                && e.Entity.CausationId == Key
            )
            .Entity;
        var debit = InventoryItemConsumed.Parser.ParseFrom(outbox.Payload);
        var item = db.Items.Local.Single(i => i.Id == Guid.Parse(debit.ItemId));
        var effects = ConsumableEffectView.From(item);
        var remaining = result is ConsumeCombatConsumableResult c
            ? c.RemainingQuantity
            : debit.RemainingQuantity;
        var at = outbox.OccurredAtUtc;
        // PostgreSQL timestamps are precise to a microsecond. Return the same value on replay.
        at = at.AddTicks(-(at.Ticks % 10));
        var stream = new InventoryStream(db, Run, Hero);
        await stream.LockAsync(Player, token);
        await db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO inventory_use_receipts(use_id,key,run_id,hero_id,player_id,item_ref,combat_id,remaining,applied_at,effects)
            VALUES ({UseId},{Key},{Run},{Hero},{Player},{ItemRef},{Combat},{remaining},{at},
                    {JsonSerializer.Serialize(effects, InventoryStream.Json)}::jsonb)
            """,
            token
        );
        await stream.AppendAsync(
            "R07",
            new
            {
                UseId,
                ItemId = item.Id,
                debit.ItemInstanceId,
                CombatId = Combat,
                ActionId = Combat.HasValue ? (Guid?)UseId : null,
                AppliedAt = at,
                Context = Combat.HasValue ? "combat" : "exploration",
                IsFlask = Flasks.IsFlask(item.Id),
                Quantity = 1,
                debit.RemainingQuantity,
                EffectCodes = effects.Select(x => x.EffectCode),
                Effects = effects,
                CatalogVersion = 1,
                UseSeq = 1 + await stream.CountAsync("R07", token),
            },
            at,
            token
        );
        await stream.RefreshClosureAsync(at, token);
        return result is ConsumeCombatConsumableResult combat
            ? combat with
            {
                UseId = UseId,
                AppliedAt = at,
            }
            : ((ConsumeConsumableResult)result) with
            {
                UseId = UseId,
                AppliedAt = at,
            };
    }
}
