using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Reward.Domain.Entities;

namespace Reward.Infrastructure.Persistence.Configurations;

public sealed class ItemConfiguration : IEntityTypeConfiguration<Item>
{
    public void Configure(EntityTypeBuilder<Item> builder)
    {
        builder.ToTable("item", table =>
            table.HasCheckConstraint("ck_item_base_damage", "base_damage >= 0")
        );
        builder.Property(x => x.BaseDamage).HasColumnName("base_damage").HasDefaultValue(0);
        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.CategoryId).HasColumnName("category_id");
        builder.Property(x => x.RarityId).HasColumnName("rarity_id");
        builder.Property(x => x.Name).HasColumnName("name");
        builder.Property(x => x.Description).HasColumnName("description");
        builder.Property(x => x.CatalogueCode).HasColumnName("catalogue_code").HasMaxLength(96);
        builder
            .Property(x => x.VisualKey)
            .HasColumnName("visual_key")
            .HasMaxLength(48)
            .HasDefaultValue("");
        builder.HasIndex(x => x.CatalogueCode);
        builder.Property(x => x.LevelRequired).HasColumnName("level_required");
        builder.Property(x => x.Stackable).HasColumnName("stackable");
        builder.Property(x => x.CreatedAt).HasColumnName("created_at");
        builder.Property(x => x.UpdatedAt).HasColumnName("updated_at");
        builder
            .HasOne(x => x.Category)
            .WithMany(x => x.Items)
            .HasForeignKey(x => x.CategoryId)
            .OnDelete(DeleteBehavior.Restrict);
        builder
            .HasOne(x => x.Rarity)
            .WithMany(x => x.Items)
            .HasForeignKey(x => x.RarityId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
