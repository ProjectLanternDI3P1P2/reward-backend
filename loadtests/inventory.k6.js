// Inventory load test (k6). Protocol, hypotheses and how to read the results:
// docs/load-testing-inventory.md
//
//   k6 run -e BASE_URL=http://localhost:8080 loadtests/inventory.k6.js
//
// Targets the Reward service directly (not the gateway) so that what is measured is
// Reward and its PostgreSQL database only. Uses the three seeded test heroes.

import http from "k6/http";
import { check } from "k6";
import { Trend } from "k6/metrics";

const BASE_URL = __ENV.BASE_URL || "http://localhost:8080";
// Inventory routes are player routes: Reward checks that the hero belongs to the caller
// (X-User-Id, normally set by the API Gateway). The development Player mock accepts any
// user as the owner of the three seeded heroes.
const PLAYER = { "X-User-Id": __ENV.USER_ID || "loadtest-player" };
const HEROES = [
  "11111111-1111-1111-1111-111111111111",
  "22222222-2222-2222-2222-222222222222",
  "33333333-3333-3333-3333-333333333333",
];

const readDuration = new Trend("inventory_read_duration", true);
const writeDuration = new Trend("inventory_write_duration", true);

export const options = {
  scenarios: {
    // 1. Read ramp: the game opens the bag far more often than it changes it.
    //    Arrival rate is fixed, so a slow server shows up as latency and dropped
    //    iterations instead of silently lowering the load.
    reads: {
      executor: "ramping-arrival-rate",
      exec: "readInventory",
      startRate: 10,
      timeUnit: "1s",
      preAllocatedVUs: 50,
      maxVUs: 300,
      stages: [
        { target: 50, duration: "1m" },
        { target: 200, duration: "2m" },
        { target: 200, duration: "2m" },
        { target: 0, duration: "30s" },
      ],
    },
    // 2. Hot hero: equip/unequip on ONE hero from many clients at once. Every write
    //    takes the inventory row lock (SELECT ... FOR UPDATE), so this measures
    //    serialisation per hero, the worst case for a single player.
    hotHeroWrites: {
      executor: "constant-vus",
      exec: "toggleEquipment",
      vus: 20,
      duration: "2m",
      startTime: "30s",
    },
  },
  thresholds: {
    // Objectives tied to the player experience (opening the bag must feel instant).
    inventory_read_duration: ["p(95)<200", "p(99)<500"],
    inventory_write_duration: ["p(95)<500"],
    http_req_failed: ["rate<0.01"],
    dropped_iterations: ["count<100"],
  },
};

/** Finds, for each hero, one equippable item and a compatible slot. */
export function setup() {
  const targets = {};
  for (const heroId of HEROES) {
    const response = http.get(
      `${BASE_URL}/api/rewards/v1/heroes/${heroId}/inventory`,
      { headers: PLAYER },
    );
    if (response.status !== 200) continue;
    const item = response
      .json()
      .items.find((candidate) => (candidate.compatibleSlots || []).length > 0);
    if (item)
      targets[heroId] = { itemId: item.id, slotId: item.compatibleSlots[0].id };
  }
  return { targets };
}

export function readInventory() {
  const heroId = HEROES[Math.floor(Math.random() * HEROES.length)];
  const response = http.get(
    `${BASE_URL}/api/rewards/v1/heroes/${heroId}/inventory`,
    {
      headers: PLAYER,
      tags: { name: "GET inventory" },
    },
  );
  readDuration.add(response.timings.duration);
  check(response, { "read is 200": (r) => r.status === 200 });
}

export function toggleEquipment(data) {
  const heroId = HEROES[0];
  const target = data.targets[heroId];
  if (!target) return;
  const path = `${BASE_URL}/api/rewards/v1/heroes/${heroId}/inventory/items/${target.itemId}/equipment`;
  const equip = __ITER % 2 === 0;
  const response = equip
    ? http.put(path, JSON.stringify({ slotId: target.slotId }), {
        headers: { ...PLAYER, "Content-Type": "application/json" },
        tags: { name: "PUT equipment" },
      })
    : http.del(path, null, {
        headers: PLAYER,
        tags: { name: "DELETE equipment" },
      });
  writeDuration.add(response.timings.duration);
  // 204 on success; 409 is a legitimate business refusal under contention.
  check(response, {
    "write accepted or refused cleanly": (r) =>
      r.status === 204 || r.status === 409,
  });
}
