using Reward.Domain.Entities;

namespace Reward.Domain.Repositories;

public interface ICombatXpRollRepository
{
    Task<CombatXpRoll?> LockAndGetAsync(Guid combatId, CancellationToken cancellationToken);
    void Add(CombatXpRoll roll);
    Task<bool> IsConfirmedAsync(Guid combatId, CancellationToken cancellationToken);
    void AddConfirmation(CombatRewardConfirmation confirmation);
}
