using Google.Protobuf;
using MediatR;
using Reward.Contracts.Events.V1;
using Reward.Domain.Entities;
using Reward.Domain.Repositories;
using Reward.Domain.Services;

namespace Reward.Application.Features.RewardUseCase.RecordCombatXp;

public sealed class RecordCombatXpCommandHandler(
    ICombatXpRollRepository repository,
    IRandomNumberGenerator random
) : IRequestHandler<RecordCombatXpCommand, CombatXpRoll?>
{
    public async Task<CombatXpRoll?> Handle(
        RecordCombatXpCommand request,
        CancellationToken cancellationToken
    )
    {
        RewardedCombat combat = request.Combat;
        if (!combat.Won)
        {
            return null;
        }

        Guid combatId = Guid.Parse(combat.CombatId);
        var existing = await repository.LockAndGetAsync(combatId, cancellationToken);
        if (existing is not null)
        {
            return existing;
        }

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
