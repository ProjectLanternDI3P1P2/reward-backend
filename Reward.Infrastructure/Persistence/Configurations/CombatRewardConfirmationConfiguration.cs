using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Reward.Domain.Entities;

namespace Reward.Infrastructure.Persistence.Configurations;

public sealed class CombatRewardConfirmationConfiguration
    : IEntityTypeConfiguration<CombatRewardConfirmation>
{
    public void Configure(EntityTypeBuilder<CombatRewardConfirmation> builder)
    {
        builder.ToTable("combat_reward_confirmations");
        builder.HasKey(x => x.CombatId);
        builder.Property(x => x.CombatId).ValueGeneratedNever();
        builder.HasIndex(x => x.MessageId).IsUnique();
        builder
            .HasIndex(x => new { x.ConfirmedAt, x.CombatId })
            .HasFilter("\"PublishedAt\" IS NULL");
    }
}
