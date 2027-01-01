namespace Reward.Domain.Entities;

public sealed class Item
{
    public Guid Id { get; set; }
    public Guid CategoryId { get; set; }
    public Guid RarityId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;

    /// <summary>Stable authored definition; legacy rows keep their original UUID.</summary>
    public string? CatalogueCode { get; set; }

    /// <summary>Presentation key independent of the display name and sprite filenames.</summary>
    public string VisualKey { get; set; } = string.Empty;
    public int LevelRequired { get; set; }
    public int BaseDamage { get; set; }
    public bool Stackable { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public Category Category { get; set; } = null!;
    public Rarity Rarity { get; set; } = null!;
    public ICollection<ItemInstance> Instances { get; set; } = new List<ItemInstance>();
    public ICollection<ItemClassTag> ClassTags { get; set; } = new List<ItemClassTag>();
    public ICollection<ItemEffect> Effects { get; set; } = new List<ItemEffect>();
    public ICollection<ItemModifier> Modifiers { get; set; } = new List<ItemModifier>();

    /// <summary>
    /// Why a hero of this level and these classes cannot equip the item, or <c>null</c> when
    /// they can. The equip command refuses with this reason and the inventory shows it.
    /// </summary>
    public string? GetEquipBlockReason(int heroLevel, IReadOnlySet<string> heroClassTags)
    {
        // The class first: levelling up never lifts that refusal.
        if (
            ClassTags.Count > 0
            && !ClassTags.Any(tag => heroClassTags.Contains(tag.ClassTag.Label))
        )
        {
            return "Not for your class";
        }

        return heroLevel < LevelRequired ? $"Requires level {LevelRequired}" : null;
    }
}
