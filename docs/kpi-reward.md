# Reward — KPI

The instruments are defined in `Reward.Application/Observability/RewardMetrics.cs` (meter `Reward`), plus the
standard ASP.NET Core metrics. They are exported through OpenTelemetry (ADR-GLOB-009) when
`OTEL_EXPORTER_OTLP_ENDPOINT` is set, and are readable locally with `dotnet-counters` otherwise.

| # | KPI | Question it answers | Formula (from instruments) | Target | Alert if |
|---|---|---|---|---|---|
| 1 | **Inventory read latency** | Does opening the bag feel instant? | p95 of `http.server.request.duration{http.route=".../inventory", method=GET}` | p95 < 200 ms, p99 < 500 ms | p95 > 200 ms for 5 min |
| 2 | **Inventory write latency** | Do equip, use and remove stay responsive? | p95 of `reward.inventory.action.duration` | p95 < 500 ms | p95 > 500 ms for 5 min |
| 3 | **Server error rate** | Is the service healthy? | `http.server.request.duration` count with `http.response.status_code` ≥ 500 ÷ total | < 1 % | > 1 % for 5 min |
| 4 | **Inventory action success rate** | Do players manage to do what they try? | `reward.inventory.actions{outcome=success\|replayed}` ÷ all actions | > 95 % | < 90 % |
| 5 | **Full-bag refusals** | Is capacity a gameplay pain point? | `reward.inventory.actions{outcome=refused_capacity}` ÷ add + claim_chest | Trend only (game design) | Sudden spike |
| 6 | **Idempotent replays** | Are clients retrying (network trouble)? | `reward.inventory.actions{outcome=replayed}` ÷ consume + add | < 2 % | > 5 % |
| 7 | **Hero access denials** | Is someone probing other players' heroes (IDOR)? | rate of `reward.security.hero_access.denied{reason=not_owner}` | ≈ 0 | > 10/min from one user |
| 8 | **Player dependency health** | Is the authorization dependency up and fast? | p95 of `reward.player.call.duration`; share of `outcome=dependency_unavailable` | p95 < 100 ms, < 0.1 % unavailable | unavailable > 1 % |
| 9 | **Event backlog** | Are Combat and Leaderboard informed on time? | `reward.outbox.pending`, `reward.outbox.oldest_pending.age` | < 100 pending, oldest < 60 s | oldest > 300 s |
| 10 | **Event publication throughput / failures** | Can the outbox keep up? | rate of `reward.outbox.published`; `reward.outbox.publish.failures` | ≥ event production rate | failures > 0 for 5 min |

## Baseline measured on 26/11/2026 (k6, 200 000 heroes; see `docs/load-testing-inventory.md`)

| KPI | Measured | Status |
|---|---|---|
| 1. Read latency | p95 21.7 ms, p99 41.4 ms | ✅ |
| 2. Write latency (worst case: 20 clients on one hero) | p95 516 ms | ❌ slightly above |
| 3. Error rate | 0 % (49 680 requests) | ✅ |
| 9/10. Outbox | ≈ 0.5 msg/s per instance; 0 lost of 3 555 | ❌ throughput |

## Tag values

`outcome`: `success`, `replayed`, `refused_capacity`, `refused_rule`, `not_found`, `unauthorized`,
`dependency_unavailable`, `error`. `action`: `equip`, `unequip`, `remove`, `consume`, `add`, `claim_chest`.
`reason` (denials): `missing_identity`, `not_owner`. These are fixed values, never free text, so
dashboards and alerts stay stable.

Proof that each KPI is recorded with the right name, tags and value: `Reward.Test/Observability/RewardKpiTests.cs`.

## Live dashboard (proof that the KPIs are real)

Local only, no change to the repository's infrastructure: the official OpenTelemetry dashboard
for .NET (Aspire Dashboard) receives Reward's OTLP export.

```bash
docker run -d --name reward-kpi-dashboard -p 127.0.0.1:18888:18888 -p 127.0.0.1:4317:18889 \
  -e DOTNET_DASHBOARD_UNSECURED_ALLOW_ANONYMOUS=true mcr.microsoft.com/dotnet/aspire-dashboard:latest
# run Reward with:
OTEL_SERVICE_NAME=rewards OTEL_EXPORTER_OTLP_ENDPOINT=http://127.0.0.1:4317 OTEL_METRIC_EXPORT_INTERVAL=5000
# open http://localhost:18888/metrics → resource "rewards" → meter "Reward"
```

### Demo run of 26/11/2026: what the dashboard showed, cross-checked against another source

| KPI | Dashboard | Independent source | Match |
|---|---|---|---|
| 9. `reward.outbox.pending` | 6 389 at 14:20:58, then −3 every ≈ 6 s | `SELECT count(*) … WHERE published_at_utc IS NULL` = 6 389 | ✅ exact |
| 9. `reward.outbox.oldest_pending.age` | ≈ 4 226 s | SQL `now() - min(occurred_at_utc)` = 4 221 s (a few seconds earlier) | ✅ |
| 10. Outbox throughput | −3 messages per ≈ 6 s ≈ **0.5 msg/s** | Measured separately in the load test (≈ 0.5 msg/s) | ✅ |
| 7. `reward.security.hero_access.denied` | 37 (first run), split `not_owner` / `missing_identity` | Script sent 26 requests on foreign heroes + 11 without identity = 37 | ✅ exact |
| 4/6. `reward.inventory.actions` | Outcomes `success` and **`replayed`** present; ≈ 5 100 actions during k6 | Same idempotency key sent twice → second answer served from the stored result | ✅ |
| 1. Read latency | `http.server.request.duration` live during k6 | k6 client side: p95 **34.6 ms**, 0 % errors, 48 931 requests | ✅ target met |
| 2. Write latency | `reward.inventory.action.duration` live | k6 client side: p95 **656 ms** (20 writers on one hero) | ❌ target missed |

**What the dashboard revealed (and was fixed):** at first `reward.outbox.pending` showed **no data**. The
worker refreshed the backlog only after emptying the queue, and with a slow drain it never did, which is
exactly when the KPI matters. The worker now refreshes it every 5 s, even while draining or when the broker fails
(`OutboxPublisherWorker`).

**Why this run is slower than the first load test** (read p95 34.6 ms vs 21.7 ms, write 656 ms vs 516 ms):
- the connection pool was limited to 30 instead of 100;
- the outbox was draining ≈ 3 000 old events in parallel.

The read target still holds. The write target was already missed and remains the main performance follow-up,
together with outbox throughput.
