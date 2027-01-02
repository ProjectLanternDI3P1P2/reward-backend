namespace Reward.Domain.Services;

/// <summary>Coefficients in hundredths. A catalogue identity, independent of names and art.</summary>
public sealed record WeaponScaling(
    int Strength,
    int Agility,
    int Intelligence,
    bool Magical = false
)
{
    public static bool IsShortbow(string? code) =>
        code
            is "boss-stormbranch"
                or "trail-shortbow-1"
                or "trail-shortbow-2"
                or "trail-shortbow-3"
                or "trail-shortbow-4"
                or "trail-shortbow-5";

    public static WeaponScaling? For(string? code)
    {
        if (code is null)
            return null;
        if (IsShortbow(code))
            return new(0, 100, 0);
        string family = code.StartsWith("boss-", StringComparison.Ordinal)
            ? code
            : code[..Math.Max(0, code.LastIndexOf('-'))];
        return family switch
        {
            "watch-sword" or "boss-cinderblade" => new(100, 25, 0),
            "scout-twinblade" or "boss-dirge" => new(50, 100, 0),
            "delver-axe" or "boss-soulreaver" => new(120, 0, 0),
            "warden-mace" or "boss-requiem" or "boss-rootbinder" => new(100, 0, 0),
            "acolyte-wand"
            or "boss-votive"
            or "boss-singularity"
            or "boss-eclipse"
            or "boss-moonwake" => new(0, 0, 100, true),
            "watch-longbow" or "boss-hollowwatch" => new(50, 100, 0),
            "hunter-recurve" or "boss-verdant-vigil" => new(25, 120, 0),
            "hunter-spear" or "boss-trident" or "boss-deepwarden-spear" => new(75, 75, 0),
            "sentinel-pike" or "boss-last-gate-pike" => new(100, 50, 0),
            "gate-halberd" or "boss-riftlord-halberd" => new(120, 25, 0),
            _ => null,
        };
    }
}
