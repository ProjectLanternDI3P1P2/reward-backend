using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Reward.Domain.Entities;
using Reward.Domain.Enums;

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
                    value_type IN ('FLAT', 'PERCENT') AND value > 0 AND value <> 'NaN'::numeric
                    AND ((effect_code IN ('RESTORE_HP', 'RESTORE_MANA') AND duration_turns = 0)
                         OR (effect_code IN ('REGEN_HP', 'BUFF_ATTACK', 'BUFF_DEFENSE') AND duration_turns > 0))
                    """
                )
        );
        builder.Property(effect => effect.Id).HasColumnName("id");
        builder.Property(effect => effect.ItemId).HasColumnName("item_id");
        builder
            .Property(effect => effect.EffectCode)
            .HasColumnName("effect_code")
            .HasConversion(code => code.ToCode(), value => value.ToConsumableEffectCode());
        builder
            .Property(effect => effect.ValueType)
            .HasColumnName("value_type")
            .HasConversion(type => type.ToCode(), value => value.ToCombatModifierType());
        builder.Property(effect => effect.Value).HasColumnName("value").HasPrecision(18, 2);
        builder.Property(effect => effect.DurationTurns).HasColumnName("duration_turns");
        builder
            .HasOne<Item>()
            .WithMany(item => item.Effects)
            .HasForeignKey(effect => effect.ItemId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
