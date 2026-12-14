# ADR-0038 — Publish inventory changes through the transactional outbox

**Status:** Proposed

## Context

Equipping, unequipping and consuming change Reward's database, but other
services must learn about it:

- the shared architecture lists `rewards.equipment-changed.v1` and
  `rewards.inventory-item-consumed.v1` as Reward events, used by Combat and
  Leaderboard, and Leaderboard is already subscribed to both;
- US-INV-06 requires that "Combat receives the new effects".

Reward never published them. The change spans two systems (PostgreSQL and
RabbitMQ), so it is a **distributed transaction**. The two naive approaches both
fail:

| Approach | Failure |
| --- | --- |
| Save, then publish | Crash or broker down after the commit: the change exists, the event is lost forever. |
| Publish, then save | The save fails or rolls back: consumers act on a change that never happened. |
| Two-phase commit (XA) | Not supported by RabbitMQ; couples availability of both systems; rejected by ADR-GLOB-005. |
| Saga with compensation | Unnecessary: Reward is the only writer. There is no multi-service business step to undo, only a fact to announce. |

## Decision

Use the **transactional outbox** already in place for chest loot:

1. The command handler adds an `OutboxMessage` to the same `DbContext` as the
   inventory change (`IInventoryRepository.AddOutboxMessage`). The MediatR
   transaction behaviour (ADR-0034) commits both in **one** PostgreSQL transaction:
   both are saved or neither is.
2. `OutboxPublisherWorker` publishes committed rows to the `rewards.events` topic
   exchange (routing key `<type>.v<version>`), and marks them published only after
   the broker confirms.
3. Delivery is therefore **at-least-once**. Consumers deduplicate on the envelope
   `message_id` (ADR-0025).

| Command | Event | Published when |
| --- | --- | --- |
| Equip | `EquipmentChanged` (`EQUIPPED`, slot codes, displaced items) | Always on success |
| Unequip | `EquipmentChanged` (`UNEQUIPPED`, freed slot codes) | Only if the item was equipped (a no-op publishes nothing) |
| Consume | `InventoryItemConsumed` (idempotency key, remaining quantity) | Only on the first execution of an idempotency key |

`correlation_id` is the hero id, so consumers can order per hero.
`causation_id` of a consumption is the client idempotency key.

## Consequences

- No lost and no phantom events: an event exists if and only if its change was
  committed. This is proven by unit tests (`InventoryOutboxEventsTests`: committed
  → one event; refused, no-op or replay → none).
- A business use is counted once even if the client retries (idempotency key) and
  even if the broker redelivers (consumer dedup on `message_id`).
- Consumers see the change **eventually** (≤ about 1 s worker poll in normal
  operation). Combat must read active equipment through gRPC at fight start, as
  today, rather than rely on the event for correctness.
- New contract messages in `reward_events_v1.proto` (additive). The
  `Reward.Contracts` package version is bumped by release-please.
- Consumers in Combat and Leaderboard are owned by their squads and are not part
  of this change.
