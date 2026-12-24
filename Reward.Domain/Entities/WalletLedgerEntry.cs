namespace Reward.Domain.Entities;

public sealed class WalletLedgerEntry
{
    public Guid Id { get; set; }
    public Guid WalletId { get; set; }
    public Guid? WalletHoldId { get; set; }
    public decimal Delta { get; set; }
    public string OperationKey { get; set; } = string.Empty;

    /// <summary>Explicit business origin. The amount or operation key alone cannot prove gameplay income.</summary>
    public string? TransactionSource { get; set; }
    public string? OriginKind { get; set; }
    public Guid? HeroId { get; set; }
    public Guid? RunId { get; set; }
    public Guid? CombatId { get; set; }
    public Guid? SourceId { get; set; }
    public Guid? ReversalOf { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public Wallet Wallet { get; set; } = null!;
    public WalletHold? WalletHold { get; set; }
}
