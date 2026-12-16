# Inventory: scalability and load testing

Scope: the Reward inventory routes used by the game client
(`GET /api/rewards/v1/heroes/{heroId}/inventory` and the equip, unequip and consume commands).

## 1. How the inventory scales

| Concern | Mechanism | Where |
| --- | --- | --- |
| **Stateless service, scale out** | No in-memory state between requests: any Reward instance can serve any hero. More traffic means more instances, not a bigger instance. | whole service |
| **Lookup by hero** | Unique index `ux_inventory_hero_id`. Before it, every read and every `FOR UPDATE` lock scanned the whole `inventory` table, so the cost grew with the number of heroes. | `InventoryConfiguration`, migration `AddUniqueInventoryHeroIndex` |
| **Read query size** | `AsSplitQuery()`: one SQL query per collection instead of a JOIN that repeats inventory and item columns for each stack × equipment row (cartesian explosion). | `InventoryRepository.GetByHeroIdAsync` |
| **Write concurrency** | Pessimistic row lock **per hero** (`SELECT … FOR UPDATE`). Two writes on the same hero are serialised; writes on different heroes never wait for each other. Contention therefore stays local to one player. | `GetByHeroIdForUpdateAsync` |
| **Replays under load** | Idempotency key on consumption (unique index): a client retry after a timeout never consumes twice. | `ConsumableUse.IdempotencyKey` |
| **Event publishing** | Outbox drained by a background worker with `FOR UPDATE SKIP LOCKED`: several Reward instances can drain the same outbox in parallel without publishing a row twice. The HTTP request never waits for RabbitMQ. | `OutboxDispatcher` |

Known limits, not addressed here:
- Each worker polls every second when idle. With many instances this means more empty polls (cheap, but not free).
- The outbox table only grows (published rows are kept). It needs a purge job at high volume.
- Equipment slots are static reference data that could be cached in memory. They are read once per inventory read today (5 rows).

## 2. Load test protocol

**Tool:** [k6](https://k6.io). **Script:** `loadtests/inventory.k6.js`.

### Hypotheses and objectives

Opening the bag must feel instant, and changing equipment must stay well under the delay a player notices.

| Metric | Objective |
| --- | --- |
| Read p95 / p99 | < 200 ms / < 500 ms |
| Write p95 | < 500 ms |
| Error rate (non-business) | < 1 % |
| Dropped iterations (server could not keep up) | < 100 |

### Scenarios

1. **`reads`**: ramping *arrival rate* 10 → 50 → 200 req/s, held for 2 minutes. An arrival rate (not a VU count) keeps the offered load constant: a slow server shows up as latency and dropped iterations instead of hiding behind fewer requests.
2. **`hotHeroWrites`**: 20 clients toggling equip/unequip on **one** hero, which is the worst case for the per-hero row lock. A `409` is a legitimate business answer under contention, not an error.

### Reproducible setup

1. Start PostgreSQL and RabbitMQ: `docker compose -f compose.dev.yaml up -d`.
2. Run Reward in **Release** with the seeded data (three test heroes `1111…`, `2222…`, `3333…`).
3. Use the same machine, no other load, and a warm-up: discard the first run.
4. Run: `k6 run -e BASE_URL=http://localhost:<port> loadtests/inventory.k6.js --summary-export=result.json`
5. Run it **twice**: once on `dev` without the index migration, once with it. Compare `inventory_read_duration` and `inventory_write_duration` (p95, p99).
6. To check scale out, start 2 Reward instances behind a local load balancer and repeat. Read throughput should roughly double and the outbox must not publish duplicates (count messages vs `outbox_message` rows).

### Results — 26/11/2026

**Environment:**
- Reward built in **Release** and run locally (Windows, .NET 10), with logs at Warning so console I/O does not skew timings.
- Isolated PostgreSQL 17 and RabbitMQ 4 containers, separate from the shared local stack.
- k6 run from the `grafana/k6` image.
- Database: seed + **200 000 synthetic inventories**. With only the 3 seeded heroes, a full scan is as fast as an index lookup and the comparison would mean nothing.
- Same script for both runs. The only difference is the `ux_inventory_hero_id` index (dropped for the run without it, then recreated).

Raw outputs are in `loadtests/results/` (`with-index.*`, `without-index.*`).

| Run | Read p95 | Read p99 | Read avg | Write p95 (hot hero) | Errors | Dropped | Throughput |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Without index | **2.80 s** ❌ | 3.25 s ❌ | 1.53 s | **11.56 s** ❌ | 0 % | **9 521** ❌ | 106 req/s |
| With index + split query | **21.7 ms** ✅ | 41.4 ms ✅ | 16.5 ms | **516 ms** ❌ | 0 % | **0** ✅ | 150 req/s |

`EXPLAIN ANALYZE` without the index shows a sequential scan: *Rows Removed by Filter: 200002*, 17.7 ms per lookup, before any lock wait.

**Reading the results:**

1. **The index is the bottleneck fix.** Read p95 is about **130× faster**. The server keeps up with the full 200 req/s ramp (0 dropped, against 9 521 before). Write latency drops 22× because each `FOR UPDATE` no longer scans 200 000 rows while holding up the other writers.
2. **Hot-hero writes miss the 500 ms target (516 ms).** This is the expected cost of the per-hero lock: 20 clients writing the **same** hero are served one after the other, and each waits for those in front (median 395 ms). A real player does not send 20 parallel equips. The scenario is a deliberate worst case. Options if it matters:
   - rate-limit writes per hero;
   - switch to optimistic concurrency (version column + retry);
   - accept it and set the objective per player instead of under artificial contention.
3. **Transactional outbox, verified end to end:**
   - **3 555** `rewards.equipment-changed` events were written, one per committed equip/unequip, with 3 555 distinct ids. Nothing was lost.
   - While no queue was bound to the exchange, RabbitMQ refused them (`312 NO_ROUTE`, `mandatory` publish). They **stayed pending in the outbox** instead of being dropped.
   - After binding a test queue, published rows and messages in the queue matched, within the management API's refresh delay.
4. **Outbox throughput is a real limit: about 0.5 msg/s per instance** (187 published in about 6 min). `RabbitMqMessagePublisher` opens a new connection and a confirmed channel **for every message**, by design ("short-lived resources"). Delivery is safe, but at this rate a burst of 3 555 events takes about 2 h to drain. **Follow-up:** reuse a long-lived connection and channel, and publish in batches with confirms. Several instances already drain in parallel (`SKIP LOCKED`), which multiplies the rate but does not fix the per-message cost.

Not done: the 2-instance run (step 6 of the protocol).
