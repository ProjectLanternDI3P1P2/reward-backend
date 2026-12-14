# ADR-0037 — Expose capacity and equipment slots in the inventory read model

**Status:** Proposed

## Context

The game client needs an inventory screen (US-INV-01, 05 to 09). The existing
`GET /api/rewards/v1/heroes/{heroId}/inventory` response did not allow it:

- `PUT .../items/{id}/equipment` requires a `slotId` (a GUID), but nothing told
  the client which slots exist or which ones an item may occupy;
- US-INV-09 asks to display used and available capacity "from the service
  response", but the capacity was only known inside `Inventory.Receive`;
- the slot rules per category lived as a private method of the equip handler,
  so any second consumer would have had to copy them.

Three options were considered:

| Option | Pros | Cons |
| --- | --- | --- |
| A. New endpoints (`GET equipment-slots`, `GET capacity`) | Small payloads | 3 round trips for one screen; client recomputes compatibility |
| B. Client hard-codes slots and limits | No backend change | Duplicates business rules; breaks silently when they change |
| **C. Enrich the existing read model (additive)** | One call; rules stay in Reward | Slightly larger payload |

## Decision

Option C. The inventory response gains, **additively** (ADR-0019: no new URL
version because no field is removed or renamed):

- `capacity: { items: { used, limit }, potions: { used, limit } }`, computed by
  `Inventory.CountOccupiedSlots` / `Inventory.GetCapacity`, the same methods
  `Inventory.Receive` uses to refuse an addition;
- per item, `equippedSlots` and `compatibleSlots` (`{ id, name }`).

Slot compatibility moves to the domain
(`ItemCategoryEquipmentExtensions.GetCompatibleSlotNames`) and is shared by the
equip command and the read model: the client is never offered a slot the
command would refuse.

## Consequences

- Existing clients keep working: every new field has a default and positional
  record parameters are unchanged; the gRPC `GetHeroInventory` contract is not
  modified (Combat and Dungeon do not need these fields).
- The read query performs one extra lookup (five equipment slot rows).
- Capacity and slot rules have a single source of truth.
- Not addressed here: hero ownership is still not verified on inventory routes
  (it needs a Player lookup, as `GetRunRewardDistribution` does). Tracked as a
  follow-up; the client already handles 401/403.
