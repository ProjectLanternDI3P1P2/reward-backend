using Google.Protobuf;
using Google.Protobuf.WellKnownTypes;
using MediatR;
using Reward.Contracts.Events.V1;
using Reward.Domain.Entities;
using Reward.Domain.Repositories;
using Reward.Domain.Services;

namespace Reward.Application.Features.RewardUseCase.RecordCombatXp;

public sealed class RecordCombatXpCommandHandler(
    ICombatXpRollRepository repository,
    IRandomNumberGenerator random,
    IClock clock,
    ICombatLootSettlement? loot = null
) : IRequestHandler<RecordCombatXpCommand, CombatXpRoll?>
{
    public async Task<CombatXpRoll?> Handle(
        RecordCombatXpCommand request,
        CancellationToken cancellationToken
    )
    {
        RewardedCombat combat = request.Combat;
        if (!combat.Won || request.IsSimulated)
        {
            return null;
        }

        Guid combatId = Guid.Parse(combat.CombatId);
        var existing = await repository.LockAndGetAsync(combatId, cancellationToken);
        // A pre-upgrade roll already settled this combat. Never manufacture
        // a missing proof from a replay, or reroll a no-beneficiary decision.
        if (existing is not null || await repository.IsConfirmedAsync(combatId, cancellationToken))
            return existing;

        bool hasRecipients = combat.Participants.Count > 0;
        if (hasRecipients && request.Loot is { Count: > 0 } enemies)
            await (
                loot ?? throw new InvalidOperationException("Missing combat loot settlement.")
            ).GrantAsync(enemies, cancellationToken);
        var confirmation = new CombatRewardsConfirmed
        {
            RewardsConfirmationId = Guid.NewGuid().ToString("D"),
            CombatId = combat.CombatId,
            RunId = combat.RunId,
            DungeonAcceptanceId = combat.MessageId,
            ConfirmedAt = Timestamp.FromDateTimeOffset(clock.UtcNow),
            Revision = 1,
            Status = hasRecipients
                ? CombatRewardStatus.RollRecorded
                : CombatRewardStatus.NoBeneficiaries,
        };
        // The command transaction commits both outboxes together, including on retries.
        repository.AddConfirmation(
            new CombatRewardConfirmation
            {
                CombatId = combatId,
                MessageId = Guid.Parse(confirmation.RewardsConfirmationId),
                ConfirmedAt = confirmation.ConfirmedAt.ToDateTimeOffset(),
                Payload = confirmation.ToByteArray(),
            }
        );
        if (!hasRecipients)
            return null;

        Guid messageId = Guid.NewGuid();
        var result = new CombatXp
        {
            MessageId = messageId.ToString("D"),
            Combat = combat,
            Amount = CombatXpFormula.ForParty(
                CombatXpFormula.Draw(combat.DungeonLevel, combat.Floor, random),
                // Legacy Dungeon messages omit the starting size. Keep using the number of
                // fighters for the draw only, before KOs are removed from the recipient list.
                combat.PartySize == 0
                    ? request.FighterCount
                    : combat.PartySize
            ),
            FormulaVersion = CombatXpFormula.Version,
        };

        // Freeze the recipient list and encounter, including the original timestamp.
        // Neither the loot system nor subsequent player state participates in a replay.
        var roll = new CombatXpRoll
        {
            CombatId = combatId,
            RunId = Guid.Parse(combat.RunId),
            OccurredAtUtc = combat.OccurredAt.ToDateTimeOffset(),
            Amount = result.Amount,
            FormulaVersion = result.FormulaVersion,
            MessageId = messageId,
            Payload = result.ToByteArray(),
        };
        repository.Add(roll);
        return roll;
    }
}
