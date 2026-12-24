using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Reward.Application.Features.InventoryUseCase.CaptureCombatInventorySnapshot;
using Reward.Application.Features.InventoryUseCase.ConsumeCombatConsumable;
using Reward.Application.Features.InventoryUseCase.ConsumeConsumable;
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
    Guid? Action,
    string Key
)
{
    public static InventoryDebit? From(object request) =>
        request switch
        {
            ConsumeConsumableCommand { RunId: { } run, UseId: { } id, PlayerId: { } player } c =>
                new(run, c.HeroId, player, c.ItemInstanceId, id, null, null, c.IdempotencyKey),
            ConsumeCombatConsumableCommand
            {
                CombatId: { } combat,
                UseId: { } id,
                PlayerId: { } player
            } c => new(
                c.RunId,
                c.HeroId,
                player,
                c.RunItemId,
                id,
                combat,
                c.ActionId,
                c.IdempotencyKey
            ),
            _ => null,
        };

    private sealed record Receipt(
        Guid UseId,
        Guid Run,
        Guid Hero,
        Guid Player,
        Guid ItemRef,
        Guid? Combat,
        Guid? Action,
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
                       item_ref AS "ItemRef",combat_id AS "Combat",action_id AS "Action",remaining AS "Remaining",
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
            || prior.Action != Action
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
        if (!await InventoryBoundary.AcceptsAsync(db, Hero, Run, token))
            throw new RunInventorySessionNotFoundException(Hero, Run);
        var debit = result switch
        {
            ConsumeConsumableResult { Debit: { } used } => used,
            ConsumeCombatConsumableResult { Debit: { } used } => used,
            _ => throw new InvalidOperationException("Identified use returned no bag debit."),
        };
        var effects = debit.Effects;
        var remaining = result is ConsumeCombatConsumableResult c
            ? c.RemainingQuantity
            : debit.RemainingQuantity;
        var at = debit.AppliedAt;
        // PostgreSQL timestamps are precise to a microsecond. Return the same value on replay.
        at = at.AddTicks(-(at.Ticks % 10));
        var stream = new InventoryStream(db, Run, Hero);
        await stream.LockAsync(Player, token);
        await db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO inventory_use_receipts(use_id,key,run_id,hero_id,player_id,item_ref,combat_id,action_id,remaining,applied_at,effects)
            VALUES ({UseId},{Key},{Run},{Hero},{Player},{ItemRef},{Combat},{Action},{remaining},{at},
                    {JsonSerializer.Serialize(effects, InventoryStream.Json)}::jsonb)
            """,
            token
        );
        await stream.AppendAsync(
            "R07",
            new
            {
                UseId,
                debit.ItemId,
                debit.ItemInstanceId,
                CombatId = Combat,
                ActionId = Action,
                AppliedAt = at,
                Context = Combat.HasValue ? "combat" : "exploration",
                IsFlask = Flasks.IsFlask(debit.ItemId),
                Quantity = 1,
                debit.RemainingQuantity,
                EffectCodes = effects.Select(x => x.EffectCode),
                Effects = effects,
                UseSeq = 1 + await stream.CountAsync("R07", token),
            },
            at,
            token
        );
        await stream.RefreshClosureAsync(at, token);
        return result is ConsumeCombatConsumableResult combat
            ? combat with
            {
                Debit = null,
                UseId = UseId,
                AppliedAt = at,
            }
            : ((ConsumeConsumableResult)result) with
            {
                Debit = null,
                UseId = UseId,
                AppliedAt = at,
            };
    }
}
