using Reward.Domain.Entities;
using Reward.Domain.Enums;
using Reward.Domain.Services;

namespace Reward.Application.Features.InventoryUseCase.CaptureCombatInventorySnapshot;

public sealed record CombatInventoryView(
    Guid HeroId,
    Guid RunId,
    CombatWeaponView? ActiveWeapon,
    IReadOnlyList<CombatConsumableView> Consumables,
    IReadOnlyList<CombatEquipmentModifierView> EquipmentModifiers,
    DateTimeOffset CapturedAt
)
{
    public IReadOnlyList<PowerSpec> Powers { get; init; } = [];
    public IReadOnlyList<CombatEquippedItemView> EquipmentLook { get; init; } = [];

    public static CombatInventoryView From(
        Guid heroId,
        Guid runId,
        RunInventorySession session,
        DateTimeOffset capturedAt,
        Action<Modifier> onUnknownModifier
    )
    {
        RunItemState? weapon = session.GetActiveWeapon();
        return new CombatInventoryView(
            heroId,
            runId,
            weapon is null ? null : CombatWeaponView.From(weapon, onUnknownModifier),
            session
                .GetUsableConsumables()
                .OrderBy(item => item.Item.Name, StringComparer.Ordinal)
                .ThenBy(item => item.Id)
                .Select(CombatConsumableView.From)
                .ToList(),
            session
                .GetEquipmentItemsExcept(weapon?.Id)
                .OrderBy(item => item.Item.Name, StringComparer.Ordinal)
                .ThenBy(item => item.Id)
                .SelectMany(item =>
                    CombatModifierView
                        .From(item.Item, onUnknownModifier)
                        .Select(modifier => new CombatEquipmentModifierView(
                            item.ItemId,
                            item.ItemInstanceId,
                            item.Id,
                            modifier
                        ))
                )
                .ToList(),
            capturedAt
        )
        {
            Powers = session
                .GetEquipmentItemsExcept(null)
                .Select(x => EquipmentPowers.For(x.Item.CatalogueCode))
                .OfType<PowerSpec>()
                .DistinctBy(p => p.CatalogueCode)
                .OrderBy(p => p.CatalogueCode, StringComparer.Ordinal)
                .ToArray(),
            EquipmentLook = session
                .GetEquipmentItemsExcept(null)
                .Select(item => new CombatEquippedItemView(
                    item.Item.Category.Label,
                    item.Item.Name,
                    item.Item.Rarity.Label
                )
                {
                    VisualKey = item.Item.VisualKey,
                })
                .ToList(),
        };
    }
}

public sealed record CombatEquippedItemView(string Type, string Name, string Rarity)
{
    public string VisualKey { get; init; } = string.Empty;
}

public sealed record CombatWeaponView(
    Guid RunItemId,
    Guid ItemId,
    Guid? ItemInstanceId,
    string Name,
    int BaseDamage,
    IReadOnlyList<CombatModifierView> Modifiers
)
{
    public WeaponScaling? Scaling { get; init; }

    public static CombatWeaponView From(RunItemState item, Action<Modifier> onUnknownModifier) =>
        new(
            item.Id,
            item.ItemId,
            item.ItemInstanceId,
            item.Item.Name,
            item.Item.BaseDamage,
            CombatModifierView.From(item.Item, onUnknownModifier).ToList()
        )
        {
            Scaling = WeaponScaling.For(item.Item.CatalogueCode),
        };
}

public sealed record CombatConsumableView(
    Guid RunItemId,
    Guid ItemId,
    string Name,
    string Category,
    int Quantity,
    IReadOnlyList<ConsumableEffectView> Effects
)
{
    public static CombatConsumableView From(RunItemState item) =>
        new(
            item.Id,
            item.ItemId,
            item.Item.Name,
            item.Item.Category.Label,
            item.Quantity,
            ConsumableEffectView.From(item.Item)
        );
}

public sealed record ConsumableEffectView(
    ConsumableEffectCode EffectCode,
    CombatModifierType ValueType,
    decimal Value,
    int DurationTurns
)
{
    public static IReadOnlyList<ConsumableEffectView> From(Item item) =>
        item
            .Effects.OrderBy(effect => effect.EffectCode)
            .ThenBy(effect => effect.Id)
            .Select(effect => new ConsumableEffectView(
                effect.EffectCode,
                effect.ValueType,
                effect.Value,
                effect.DurationTurns
            ))
            .ToList();
}

public sealed record CombatEquipmentModifierView(
    Guid ItemId,
    Guid? ItemInstanceId,
    Guid RunItemId,
    CombatModifierView Modifier
);

public sealed record CombatModifierView(
    CombatModifierStat Stat,
    CombatModifierType Type,
    decimal Value
)
{
    public static IEnumerable<CombatModifierView> From(
        Item item,
        Action<Modifier> onUnknownModifier
    )
    {
        foreach (
            Modifier modifier in item
                .Modifiers.Select(link => link.Modifier)
                .OrderBy(modifier => modifier.Name, StringComparer.Ordinal)
                .ThenBy(modifier => modifier.Id)
        )
        {
            if (
                modifier.Stat.TryToCombatModifierStat() is CombatModifierStat stat
                && modifier.Type.TryToCombatModifierType() is CombatModifierType type
            )
            {
                yield return new CombatModifierView(stat, type, modifier.Value);
            }
            else
            {
                onUnknownModifier(modifier);
            }
        }
    }
}
