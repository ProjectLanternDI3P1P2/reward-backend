using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Reward.Domain.Entities;

namespace Reward.Infrastructure.Persistence.Configurations;

public sealed class RunConsumableUseConfiguration : IEntityTypeConfiguration<RunConsumableUse>
{
    public void Configure(EntityTypeBuilder<RunConsumableUse> builder)
    {
        builder.ToTable(
            "run_consumable_use",
            table =>
                table.HasCheckConstraint(
                    "ck_run_consumable_use_remaining_quantity",
                    "remaining_quantity >= 0"
                )
        );
        builder.HasKey(x => x.IdempotencyKey);
        builder.Property(x => x.IdempotencyKey).HasColumnName("idempotency_key").HasMaxLength(200);
        builder.Property(x => x.RunInventorySessionId).HasColumnName("run_inventory_session_id");
        builder.Property(x => x.RunItemStateId).HasColumnName("run_item_state_id");
        builder.Property(x => x.RemainingQuantity).HasColumnName("remaining_quantity");
        builder.Property(x => x.CreatedAt).HasColumnName("created_at");
        builder
            .HasOne<RunInventorySession>()
            .WithMany()
            .HasForeignKey(x => x.RunInventorySessionId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
