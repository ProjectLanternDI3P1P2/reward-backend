# Reward.Contracts

Versioned Protocol Buffers contract and generated C# gRPC client/server types for
the Reward service.

## Installation

Configure the organisation's GitHub Packages NuGet source, then pin a released
version of the package:

```xml
<PackageReference Include="Reward.Contracts" Version="[15.1.0]" />
```

For a C# gRPC consumer, also reference `Grpc.Net.Client`, create a channel for the
Reward service's internal endpoint, then construct
`Reward.Contracts.V1.RewardInventoryService.RewardInventoryServiceClient`.

The original `.proto` source is included in this package under `proto/`.

## Item appearance (15.1)

Inventory items, equipped items and combat equipment looks now carry `visual_key`.
It identifies a catalogue appearance independently of the item's display name;
consumers should retain it when forwarding cosmetic equipment data. Chest items
also carry `type` and `visual_key`, captured with the reward. Older payloads leave
these strings empty; clients can retain their legacy appearance fallback.

## Run inventory and combat loot

Dungeon calls `RewardInventoryService.OpenRunInventory` once per participant on
run start, independently of `RefillRunFlasks`. It calls `CloseRunInventory` on
run end. Both operations accept retries with the original player, hero, run
and timestamp. A replay returns false without creating a second snapshot.
Use `use_id` for one debit and `action_id` for its combat command. New
`GrantEnemyLoot` requests include `combat_id`. An enemy instance is unique
within a run. Replaying a seeded dungeon is a new run.

## Chest ownership

Dungeon passes the authenticated participant's hero as `opener_hero_id` on
`GenerateChestLoot`. Reward stores the first verified opener for each run and
chest. All replays return the original opener and the current `already_claimed`
flag. A preview with no opener cannot be claimed. Unclaimed legacy chests are
assigned on the first verified opening after migration.

Player implements `RewardPlayerService.GetOwnedHero` for personal inventory
and claims, and `GetRunParticipation` for the group rewards view. Apply the
`TrackChestOpener` migration and deploy these services together before enabling
the inventory UI.

## Combat XP

`rewards.progression` carries a direct `Reward.Contracts.Events.V1.CombatXp`
protobuf body on `rewards.combat-xp.v1`. Its AMQP message ID matches the outer
`message_id`. The nested `RewardedCombat` preserves the winning encounter's
original identifiers and end time. Formula 2 lists only heroes who remained
standing. A first-generation event does not establish whether an actor fell.
Progression credits the net `amount` once per hero and `combat_id`, excluding
departures before combat end. A zero `party_size` denotes unknown starting
size. Older producers could also estimate a missing size from combatants.
Use the run start for historical group statistics.

## Victory confirmation

Combat consumes a direct `Reward.Contracts.Events.V1.CombatRewardsConfirmed`
body from `rewards.progression` on `rewards.combat-confirmed.v1`. Its AMQP
message ID matches `rewards_confirmation_id`. Each revision 1 decision links
the original Dungeon `message_id` as `dungeon_acceptance_id` to one `combat_id`,
`run_id` and `confirmed_at`. Only wins produce this receipt. `ROLL_RECORDED`
means Reward committed its XP draw. Progression still checks departures before
crediting heroes. `NO_BENEFICIARIES` means all fighters were knocked out.
The receipt carries no amount and must never trigger a grant.
