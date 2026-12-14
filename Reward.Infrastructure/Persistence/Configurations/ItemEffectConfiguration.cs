using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Reward.Domain.Entities;

namespace Reward.Infrastructure.Persistence.Configurations;

public sealed class ItemEffectConfiguration : IEntityTypeConfiguration<ItemEffect>
{
    public void Configure(EntityTypeBuilder<ItemEffect> builder)
    {
        builder.ToTable(
            "item_effect",
            table =>
                table.HasCheckConstraint(
                    "ck_item_effect_valid",
                    """
                    (effect_code IN (1, 2) AND value_type IN (1, 2) AND value > 0 AND value <> 'NaN'::numeric AND duration_turns = 0)
                    OR (effect_code IN (3, 4, 5) AND value_type IN (1, 2) AND value > 0 AND value <> 'NaN'::numeric AND duration_turns > 0)
                    OR (effect_code = 6 AND value_type = 0 AND value = 0 AND duration_turns = 0)
                    """
                )
        );
        builder.Property(effect => effect.Id).HasColumnName("id");
        builder.Property(effect => effect.ItemId).HasColumnName("item_id");
        builder.Property(effect => effect.EffectCode).HasColumnName("effect_code");
        builder.Property(effect => effect.ValueType).HasColumnName("value_type");
        builder.Property(effect => effect.Value).HasColumnName("value").HasPrecision(18, 2);
        builder.Property(effect => effect.DurationTurns).HasColumnName("duration_turns");
        builder
            .HasOne<Item>()
            .WithMany(item => item.Effects)
            .HasForeignKey(effect => effect.ItemId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
