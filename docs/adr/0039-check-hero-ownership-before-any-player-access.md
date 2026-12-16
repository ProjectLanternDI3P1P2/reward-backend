# ADR-0039 — Check hero ownership before any player access

**Status:** Proposed

## Context

A verification on 26/11 found two defects on the hero routes
(`/api/rewards/v1/heroes/{heroId}/inventory/**` and `.../chests/{chestId}/claim`):

1. **IDOR.** The gateway authenticates the Keycloak token, but Reward never checked
   that `heroId` belongs to the caller. Any logged-in player who knew a hero id
   could read, equip, remove or consume another player's items.
2. **Mock in production.** `IHeroProfileClient` (hero level and classes, used to
   validate equipment) was registered as `MockHeroProfileClient` in **every**
   environment. That mock knows only the three seeded heroes, so equipping
   answered 404 for every real hero.

Player owns heroes and their owners (ADR-GLOB-011), but its own contract only
exposes `GetHeroAppearance`. Reward already owns a consumer contract that Player
implements: `RewardPlayerService` (ADR-0018).

## Decision

1. **One Player call answers both questions.** `GetOwnedHero(external_user_id, hero_id)`
   is added to `RewardPlayerService` and returns `is_owner`, `level` and
   `class_tags`. An unknown hero and a hero of another user give the **same**
   answer (`is_owner = false`).
2. **`HeroOwnershipBehavior`**, a MediatR behaviour, applies to every request marked
   `IHeroOwnedRequest`: inventory read, add, remove, equip, unequip, consume, and
   chest claim.

   | Case | Answer |
   | --- | --- |
   | Player request without `X-User-Id` | **401** |
   | Unknown hero, or hero of another player | **404**, identical, so nothing is disclosed |
   | Player unreachable or not implemented | **503**, access is never granted by default |
   | Owner | The handler runs; the verified profile is stored per request (`HeroAccessContext`) |

3. **Only player requests are checked.** The server identifies internal gRPC
   calls from Combat and Dungeon using endpoint metadata. All requests to
   the public controllers require the gateway identity for hero operations.
4. **Equip uses the verified profile.** It no longer asks the profile client
   itself: a single Player call per request, and equipping is refused without a
   verified hero.
5. **Mocks only behind the dev flag.** `MockHeroProfileClient` is registered only
   with `Grpc:Player:UseDevelopmentMock`, like the participation mock. Everywhere
   else, the gRPC client is used.

## Consequences

- IDOR closed on all hero routes. Covered by unit tests (behaviour, gRPC client,
  equip) and integration tests: another player gets 404 and the item stays;
  no identity gets 401.
- **Dependency on the Player squad:** Player must implement `GetOwnedHero`. Until
  then, deployed environments answer **503** on hero routes. This is fail-closed
  by design: safe, but the inventory is unavailable. **Do not deploy this change
  before Player ships the RPC**, or enable it together with it.
- One extra gRPC call (2 s deadline) per player request on hero routes.
- Not addressed here: `POST .../inventory/items` lets the owner add **any** catalogue
  item to their own hero. This route should be internal (service-to-service),
  not player-facing. Tracked separately.
