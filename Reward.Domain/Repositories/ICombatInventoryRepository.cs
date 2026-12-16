using Reward.Domain.Entities;

namespace Reward.Domain.Repositories;

public interface ICombatInventoryRepository
{
    Task<Guid?> LockInventoryAsync(Guid heroId, CancellationToken cancellationToken);

    /// <summary>
    /// Stores the first inventory of a hero, locked. Returns the existing one when a concurrent
    /// request created it first: a hero never has two.
    /// </summary>
    Task<Guid> CreateInventoryAsync(Inventory inventory, CancellationToken cancellationToken);
    Task<Inventory> LoadInventoryAsync(Guid inventoryId, CancellationToken cancellationToken);
    Task<RunInventorySession?> GetSessionAsync(
        Guid inventoryId,
        Guid runId,
        CancellationToken cancellationToken
    );
    Task<bool> SnapshotExistsAsync(
        Guid inventoryId,
        Guid runId,
        CancellationToken cancellationToken
    );
    void AddSession(RunInventorySession session);
    Task<RunConsumableUse?> LockAndGetUseAsync(string key, CancellationToken cancellationToken);
    void AddUse(RunConsumableUse use);
}
