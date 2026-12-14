using Reward.Domain.Entities;

namespace Reward.Domain.Repositories;

public interface ICombatInventoryRepository
{
    Task<Guid?> LockInventoryAsync(Guid heroId, CancellationToken cancellationToken);
    Task<Inventory> LoadInventoryAsync(Guid inventoryId, CancellationToken cancellationToken);
    Task<RunInventorySession?> GetSessionAsync(
        Guid inventoryId,
        Guid runId,
        CancellationToken cancellationToken
    );
    Task<InventorySnapshot?> GetSnapshotAsync(
        Guid inventoryId,
        Guid runId,
        CancellationToken cancellationToken
    );
    void AddSession(RunInventorySession session);
    Task<RunConsumableUse?> LockAndGetUseAsync(string key, CancellationToken cancellationToken);
    void AddUse(RunConsumableUse use);
}
