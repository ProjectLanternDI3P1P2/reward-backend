using MediatR;
using Reward.Domain.Entities;
using Reward.Domain.Enums;
using Reward.Domain.Repositories;
using Reward.Domain.Services;

namespace Reward.Application.Features.InventoryUseCase.CombatInventory;

public sealed class GetCombatInventorySnapshotCommandHandler(
    ICombatInventoryRepository repository,
    IClock clock
) : IRequestHandler<GetCombatInventorySnapshotCommand, CombatInventoryView>
{
    public async Task<CombatInventoryView> Handle(
        GetCombatInventorySnapshotCommand request,
        CancellationToken cancellationToken
    )
    {
        Guid inventoryId =
            await repository.LockInventoryAsync(request.HeroId, cancellationToken)
            ?? throw new KeyNotFoundException("Hero inventory not found.");
        RunInventorySession? session = await repository.GetSessionAsync(
            inventoryId,
            request.RunId,
            cancellationToken
        );
        if (session is null)
        {
            Inventory inventory = await repository.LoadInventoryAsync(
                inventoryId,
                cancellationToken
            );
            InventorySnapshot? existingSnapshot = await repository.GetSnapshotAsync(
                inventoryId,
                request.RunId,
                cancellationToken
            );
            session = RunInventorySession.StartCombat(
                inventory,
                request.RunId,
                clock.UtcNow,
                existingSnapshot
            );
            repository.AddSession(session);
        }

        session.EnsureActive();
        RunItemState? weapon = session
            .EquipmentStates.SingleOrDefault(equipment =>
                equipment.Slot.Name == EquipmentSlotName.RightHand.ToCode()
                && IsWeapon(equipment.RunItemState.Item.Category.Label)
            )
            ?.RunItemState;

        return new CombatInventoryView(
            request.HeroId,
            request.RunId,
            weapon is null
                ? null
                : new CombatWeaponView(
                    weapon.ItemId,
                    weapon.ItemInstanceId,
                    weapon.Item.Name,
                    weapon.Item.BaseDamage,
                    GetModifiers(weapon.Item).ToList()
                ),
            session
                .ItemStates.Where(item => item.IsAvailableConsumable)
                .OrderBy(item => item.Id)
                .Select(item => new CombatConsumableView(
                    item.Id,
                    item.ItemId,
                    item.Item.Name,
                    item.Item.Category.Label,
                    item.Quantity,
                    item.Item.Effects.OrderBy(effect => effect.EffectCode)
                        .ThenBy(effect => effect.Id)
                        .Select(effect => new ConsumableEffectView(
                            effect.EffectCode,
                            effect.ValueType,
                            effect.Value,
                            effect.DurationTurns
                        ))
                        .ToList()
                ))
                .ToList(),
            session
                .EquipmentStates.Select(equipment => equipment.RunItemState)
                .Where(item => item.Id != weapon?.Id)
                .DistinctBy(item => item.Id)
                .OrderBy(item => item.Id)
                .SelectMany(item =>
                    GetModifiers(item.Item)
                        .Select(modifier => new CombatEquipmentModifierView(
                            item.ItemId,
                            item.ItemInstanceId,
                            item.Id,
                            modifier
                        ))
                )
                .ToList(),
            clock.UtcNow
        );
    }

    private static bool IsWeapon(string category) =>
        category.ToUpperInvariant() is "WEAPON" or "SWORD" or "TWO_HANDED_SWORD";

    private static IEnumerable<CombatModifierView> GetModifiers(Item item)
    {
        foreach (Modifier modifier in item.Modifiers.Select(x => x.Modifier).OrderBy(x => x.Id))
        {
            CombatModifierStat? stat = modifier.Stat.ToUpperInvariant() switch
            {
                "ATTACK" => CombatModifierStat.Attack,
                "DEFENSE" => CombatModifierStat.Defense,
                "SPEED" => CombatModifierStat.Speed,
                _ => null,
            };
            CombatModifierType? type = modifier.Type.ToUpperInvariant() switch
            {
                "FLAT" => CombatModifierType.Flat,
                "PERCENT" => CombatModifierType.Percent,
                _ => null,
            };
            if (stat is not null && type is not null)
            {
                yield return new CombatModifierView(stat.Value, type.Value, modifier.Value);
            }
        }
    }
}
