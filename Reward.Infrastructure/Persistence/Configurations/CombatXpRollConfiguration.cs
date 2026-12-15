using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Reward.Domain.Entities;

namespace Reward.Infrastructure.Persistence.Configurations;

public sealed class CombatXpRollConfiguration : IEntityTypeConfiguration<CombatXpRoll>
{
    public void Configure(EntityTypeBuilder<CombatXpRoll> builder)
    {
        builder.ToTable(
            "combat_xp_roll",
            table =>
            {
                table.HasCheckConstraint("ck_combat_xp_roll_amount", "amount > 0");
                table.HasCheckConstraint("ck_combat_xp_roll_version", "formula_version > 0");
            }
        );
        builder.HasKey(x => x.CombatId);
        builder.Property(x => x.CombatId).HasColumnName("combat_id").ValueGeneratedNever();
        builder.Property(x => x.RunId).HasColumnName("run_id");
        builder.Property(x => x.OccurredAtUtc).HasColumnName("occurred_at_utc");
        builder.Property(x => x.Amount).HasColumnName("amount");
        builder.Property(x => x.FormulaVersion).HasColumnName("formula_version");
        builder.Property(x => x.MessageId).HasColumnName("message_id");
        builder.Property(x => x.Payload).HasColumnName("payload");
        builder.Property(x => x.PublishedAtUtc).HasColumnName("published_at_utc");
        builder.HasIndex(x => x.MessageId).IsUnique();
        builder
            .HasIndex(x => new { x.OccurredAtUtc, x.CombatId })
            .HasFilter("published_at_utc IS NULL");
    }
}
