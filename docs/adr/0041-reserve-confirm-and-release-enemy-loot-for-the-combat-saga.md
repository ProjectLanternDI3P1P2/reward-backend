# Reserve, confirm and release enemy loot for the combat saga

Combat orchestrates the end of a won combat as a saga (Combat ADR-0038, under
ADR-GLOB-005): the loot must not be kept when Dungeon refuses the combat result
for good. ADR-GLOB-005 prefers reservation and confirmation over a destructive
action followed by compensation.

Reward exposes the three steps of the saga on `RewardEnemyLootService`:

- `ReserveEnemyLoot` draws the enemy loot like `GrantEnemyLoot` and persists it as
  a `PENDING` reward whose item instances are `RESERVED`.
- `ConfirmEnemyLoot` makes the pending rewards `APPLIED` and their items
  `AVAILABLE`.
- `ReleaseEnemyLoot` makes the pending rewards `RELEASED` and removes their
  reserved items.

Each step is one local transaction. The reward key stays the idempotency cause of
the reservation; confirm and release are idempotent and serialized per enemy with
an advisory lock. A participant's player id is optional for a reservation, since
Combat only knows heroes.

## Considered Options

Grant the loot directly and revoke it on refusal: reserved items cannot be
equipped, consumed, sold or removed, so a release is always possible, while a
granted item may already be gone.

## Consequences

A confirmed reward is never released and a released reward is never confirmed or
reserved again: both answer `FAILED_PRECONDITION`.

Pending and released rewards are excluded from the run reward distribution.

Reserved items count against the inventory capacity until they are settled.
