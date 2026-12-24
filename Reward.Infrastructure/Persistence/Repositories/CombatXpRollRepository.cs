using Microsoft.EntityFrameworkCore;
using Reward.Domain.Entities;
using Reward.Domain.Repositories;

namespace Reward.Infrastructure.Persistence.Repositories;

public sealed class CombatXpRollRepository(RewardDbContext db) : ICombatXpRollRepository
{
    public async Task<CombatXpRoll?> LockAndGetAsync(
        Guid combatId,
        CancellationToken cancellationToken
    )
    {
        // The command transaction owns the lock even before there is a row to lock.
        // Another replica delivering the same combat therefore never rerolls.
        string key = $"combat-xp:{combatId:D}";
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended({key}, 0))",
            cancellationToken
        );
        return await db
            .CombatXpRolls.AsNoTracking()
            .SingleOrDefaultAsync(x => x.CombatId == combatId, cancellationToken);
    }

    public Task<bool> IsConfirmedAsync(Guid combatId, CancellationToken cancellationToken) =>
        db.CombatRewardConfirmations.AnyAsync(x => x.CombatId == combatId, cancellationToken);

    public void AddConfirmation(CombatRewardConfirmation confirmation) =>
        db.CombatRewardConfirmations.Add(confirmation);

    public void Add(CombatXpRoll roll) => db.CombatXpRolls.Add(roll);
}
