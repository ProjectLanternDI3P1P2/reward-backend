using Reward.Domain.Enums;

namespace Reward.Application.Features.InventoryUseCase.CombatInventory;

public sealed record CombatInventoryView(
    Guid HeroId,
    Guid RunId,
    CombatWeaponView? ActiveWeapon,
    IReadOnlyList<CombatConsumableView> Consumables,
    IReadOnlyList<CombatEquipmentModifierView> EquipmentModifiers,
    DateTimeOffset CapturedAt
);

public sealed record CombatWeaponView(
    Guid ItemId,
    Guid? ItemInstanceId,
    string Name,
    int BaseDamage,
    IReadOnlyList<CombatModifierView> Modifiers
);

public sealed record CombatConsumableView(
    Guid RunItemId,
    Guid ItemId,
    string Name,
    string Category,
    int Quantity,
    IReadOnlyList<ConsumableEffectView> Effects
);

public sealed record ConsumableEffectView(
    ConsumableEffectCode EffectCode,
    CombatModifierType ValueType,
    decimal Value,
    int DurationTurns
);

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
);
