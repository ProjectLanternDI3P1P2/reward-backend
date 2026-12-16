# .NET Backend Service Template

Deployment parameters and target service communications are documented in
[deployment configuration](docs/deployment-configuration.md).

Starting point for a backend microservice: a .NET 10 Clean Architecture solution,
the CI pipeline that guards it, and the branching flow that releases it.

Vocabulary is defined in [CONTEXT.md](./CONTEXT.md). Shared technical choices are
recorded in [BACKEND_TECHNICAL_DECISIONS.md](./BACKEND_TECHNICAL_DECISIONS.md),
and the decisions behind this repository's own shape in [docs/adr](./docs/adr).

## Structure

```text
Reward.Domain/          entities, enums, domain services, repository interfaces
Reward.Application/     commands, queries, handlers, validators, pipeline behaviours
Reward.Infrastructure/  EF Core, repository implementations, external services
Reward.Presentation/    HTTP API: controllers, DTOs, middleware
Reward.Contracts/       owned Protobuf contracts and generated gRPC client/server types
Reward.Test/            xUnit tests for all of the above
```

`Presentation` is the Clean Architecture layer name for the HTTP API. There is no
user interface.

## Commands

```powershell
dotnet tool restore
dotnet restore Reward.Presentation.slnx
dotnet build Reward.Presentation.slnx
dotnet test --solution Reward.Presentation.slnx
dotnet run --project Reward.Presentation/Reward.Presentation.csproj
```

## Private NuGet packages

When a restore needs a private `*.Contracts` package from GitHub Packages, define
these credentials in the current PowerShell session before `dotnet restore` or
`dotnet run`:

```powershell
$env:NuGetPackageSourceCredentials_github = "Username=<github-login>;Password=<personal-access-token>;ValidAuthenticationTypes=Basic"
```

The token needs the `read:packages` scope. The `github` suffix matches the source
name in `NuGet.config`; never commit the token or add it to a tracked `.env` file.

### Tests

Run unit tests only:

```powershell
dotnet test --solution Reward.Presentation.slnx --filter "FullyQualifiedName!~Integration"
```

Controller integration tests need PostgreSQL. Start Compose, then run the
integration suite:

```powershell
docker compose up -d postgres
dotnet test --solution Reward.Presentation.slnx --filter "FullyQualifiedName~Integration"
```

Compose exposes PostgreSQL on port `5433`. Tests create, migrate, reset and drop
their own per-domain databases. For another server, provide its administrative
connection (the administrative database is never reset):

```powershell
$env:REWARD_TEST_DATABASE_CONNECTION="Host=localhost;Port=5433;Database=reward;Username=reward"
dotnet test --solution Reward.Presentation.slnx --filter "FullyQualifiedName~Integration"
```

Run all tests with:

```powershell
dotnet test --solution Reward.Presentation.slnx
```

## Combat XP

A winning combat produces a single XP amount for Dungeon’s combat roster.
Reward forwards the full roster, including fallen heroes. Progression checks
Player’s departure times and excludes anyone who left before combat ended.
A loss earns no XP and leaves previous victories intact.
This flow is independent of item drops, inventory capacity, survival and the
eventual run outcome.

Version 1 uses the frozen run level `D` and encounter floor `F` from 1 to 4.
The mean is `100 × 1.35^(F − 1) × (1 + 0.20 × (D − 1) + 0.02 × (D − 1)²)`.
Reward draws a uniform integer between 80% and 120% of that mean, inclusive.
Both endpoints use decimal arithmetic and round midpoints away from zero.

The first delivery locks the combat key and commits the roll, formula version
and complete outgoing protobuf in `combat_xp_roll`. Redelivery reads the same
decision by `combat_id`. This table doubles as an outbox. The worker publishes
pending rows with mandatory routing and confirms, preserving the original
message ID and bytes on retries. Progression deduplicates individual credits by
`(combat_id, hero_id)`.

See [broker and migration configuration](docs/deployment-configuration.md#xp-de-combat).
Set `REWARD_TEST_RABBITMQ_CONNECTION` alongside the PostgreSQL test connection
to exercise redelivery and recovery from an unroutable XP publication.

## Enemy loot in the end-of-combat saga

Combat orchestrates the end of a won combat as a saga (no distributed transaction,
see ADR-GLOB-005). `RewardEnemyLootService` exposes its Reward steps:

1. `ReserveEnemyLoot` draws the loot of each defeated enemy like `GrantEnemyLoot`,
   but stores it as a `PENDING` reward whose item instances are `RESERVED`: they
   show in the inventory and count against its capacity, but cannot be equipped,
   consumed, sold or removed. `participants.player_id` may be empty, since Combat
   only knows heroes. A replay returns the loot already reserved.
2. `ConfirmEnemyLoot` applies the pending rewards of the given enemies once Dungeon
   accepted the result: the rewards become `APPLIED` and their items `AVAILABLE`.
3. `ReleaseEnemyLoot` is the compensation when Dungeon refuses the result for good:
   the pending rewards become `RELEASED` and their reserved items are removed.

Confirm and release are idempotent and serialized per enemy. A confirmed reward is
never released, a released one is never confirmed or reserved again: both answer
`FAILED_PRECONDITION`. A hero whose inventory is full receives nothing, as with
`GrantEnemyLoot`. Pending and released rewards are excluded from the run reward
distribution.

## Run reward distribution

`GET /api/rewards/v1/runs/{dungeonRunId}/rewards` returns the run's reward
distribution to confirmed participants. The top-level `viewerPlayerId` is the
connected player's internal UUID from Player's `GetRunParticipation` response.
It is present even when `distributions` is empty and is `null` when Player
confirms participation without providing a usable ID, including with the local
development mock. Clients can compare it with `recipients[].playerId` to mark
the connected player's rewards when both IDs are available.

## Internal gRPC contract

`Reward.Contracts` owns the versioned `Reward_player_v1.proto` contract and the
generated C# gRPC types. It is referenced locally by the server projects; it never
pulls this service's Domain or Application types into the wire contract.

The template exposes `RewardPlayerService/GetPlayer` on its internal gRPC endpoint.
The REST API remains the client-facing interface. Locally, gRPC listens on
`http://localhost:8081`; Docker binds it only to loopback. In Kubernetes, expose
that port through an internal-only Service, never through the ingress.

Concrete gRPC service implementations in `Presentation/Grpc/Services` are mapped
automatically at startup. A new service only needs to inherit from its generated
contract base class; no additional `MapGrpcService<T>()` call is needed.

`Infrastructure/Grpc/Clients/PlayerGrpcClient` shows the consumer-side pattern.
Handlers depend on the `Application/Ports/IPlayerClient` port and its application
model, never on Protobuf or gRPC types. The adapter uses the generated typed client,
maps its response, and applies the configurable `Grpc:Player:TimeoutSeconds` deadline.

`Reward.Contracts` has an independent release line. A change outside
`Reward.Contracts/` never releases the package. When a contract release is made,
release-please creates a `contracts-vN.0.0` tag and `publish-contracts.yaml`
publishes the matching NuGet package to GitHub Packages. The contract number used
by consumers is therefore V1, V2, V3, and so on; minor and patch contract package
versions are deliberately never generated. A consuming repository configures its
NuGet source as `https://nuget.pkg.github.com/<organisation>/index.json` and pins a
released `Reward.Contracts` version.

The package page appears after the first release. To let a consuming repository's
GitHub Actions workflow restore the package without a personal token, grant that
repository `Read` access under **Package settings > Manage Actions access**. Its
workflow then needs `permissions: { packages: read }` and can authenticate its NuGet
source with the automatically-provided `GITHUB_TOKEN`. Developers authenticate once
on their own workstation with a personal access token (classic) scoped to
`read:packages`; neither kind of token belongs in a repository.

## Running the stack

```bash
docker compose up -d --build
```

The API listens on <http://localhost:8080>, Postgres on host port 5433, and the
RabbitMQ management UI on <http://localhost:15672> (`Reward` / `Reward`). Because
`ASPNETCORE_ENVIRONMENT` is `Development`, the OpenAPI document is served at
`/openapi/v1.json` and the Scalar UI at `/scalar`.

```bash
curl http://localhost:8080/health/live
curl http://localhost:8080/health/ready
docker compose down -v   # -v also drops the database volume
```

Apply the EF Core migrations before calling endpoints that persist data:

```powershell
dotnet tool restore
dotnet tool run dotnet-ef database update --project Reward.Infrastructure --startup-project Reward.Infrastructure
```

## Toolchain

The SDK version is pinned in `global.json`; `dotnet tool restore` installs the
coverage collector, EF Core Tools, and the git-hook runner declared in `dotnet-tools.json`.
Run `dotnet husky install` once per clone to enable the pre-commit hook — git
hook paths are local configuration and cannot be committed.

## Configuration

PostgreSQL is configured through the `ConnectionStrings` section.

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Host=localhost;Port=5432;Database=Reward;Username=Reward",
    "PasswordFile": "/run/secrets/postgres_password"
  }
}
```

`PasswordFile` is optional. It injects the password from a Docker or Kubernetes
secret instead of storing it in the configuration file.

## Database migrations

`Reward.Infrastructure` owns both the migrations and the design-time
`RewardDbContextFactory`; it is used as both the target and startup project for
EF Core Tools. This keeps `Reward.Presentation` free of the EF Core Design
dependency. The factory loads the Presentation configuration from the repository
root and lets `ConnectionStrings__DefaultConnection` override it.

```powershell
dotnet tool restore
dotnet tool run dotnet-ef migrations add <MigrationName> --project Reward.Infrastructure --startup-project Reward.Infrastructure
dotnet tool run dotnet-ef database update --project Reward.Infrastructure --startup-project Reward.Infrastructure
```

If you created the `Players` table manually while testing, start with a fresh
local volume (`docker compose down -v`, then `docker compose up -d`) before the
first `database update`; the initial migration must create that table itself.

For host-based development, `appsettings.Development.json` targets the Compose
PostgreSQL port `5433`. The Compose API uses its own `postgres:5432` connection.

## Asynchronous messaging

`IMessagePublisher` is the application seam for integration messages; its
`MessageEnvelope` contains no RabbitMQ type. `RabbitMqMessagePublisher` is the
RabbitMQ adapter registered when `RabbitMq:Enabled` is true. It serializes the
broker-independent Protobuf envelope from `Reward_events_v1.proto`, declares the
durable `Reward.events` topic exchange, and publishes each event with the routing
key `<type>.v<version>`.

Creating a player publishes `Reward.player.created.v1`, whose payload is the
versioned `PlayerCreated` Protobuf message. In Compose, the adapter connects to
the `rabbitmq` service. For a local run without the broker, leave `Enabled` false;
the no-op adapter keeps the application runnable while preserving the same
application interface.

## Branching flow

```text
feature/xxx --merge commit--> dev --merge commit--> main --> tag + CHANGELOG
                         ^                      |
                         +----- back-merge -----+
```

- `dev` is the default branch. Open every feature pull request against it and
  merge it with a **merge commit**: every commit keeps its author and its own
  line in the history.
- Promote by opening a pull request from `dev` to `main`, also merged with a
  **merge commit**. Never squash or rebase — release-please reads the individual
  commits ([ADR-0002](./docs/adr/0002-merge-strategy-depends-on-the-target-branch.md)).
- release-please then maintains independent release pull requests on `main` for
  the application and the Protocol Buffer contracts. Merging one writes its
  changelog, bumps only its version and tags it (`vX.Y.Z` for the application,
  `contracts-vN.0.0` for contracts).
- A back-merge from `main` to `dev` follows automatically
  ([ADR-0003](./docs/adr/0003-automatic-back-merge-from-main-to-dev.md)).

Commit messages follow [Conventional Commits](https://www.conventionalcommits.org):
`feat:` and `fix:` appear in the changelog and move the version, everything else
(`chore:`, `ci:`, `refactor:`, `test:`, `docs:`, `build:`, `style:`) is hidden and
moves nothing. Since every commit reaches `main`, every commit message is checked:
by a `commit-msg` hook locally and by the `Commitlint` job in CI. The full rules
are in [docs/GIT_RULES.md](./docs/GIT_RULES.md).

## Continuous integration

| Workflow | Runs on | Does |
| --- | --- | --- |
| `ci.yaml` | PR to `dev` / `main`, push to `main` | Calls the reusable lint, test and build workflows |
| `commitlint.yaml` | PR to `dev` / `main` | Checks every commit message of the pull request |
| `sonar.yaml` | PR and push to `dev`, except Dependabot | Builds and tests under the SonarScanner for .NET, uploads coverage |
| `security.yml` | PR to `dev` / `main`, push to `main` | Trivy filesystem scan, zizmor workflow audit |
| `release-please.yaml` | push to `main` | Maintains the release pull request |
| `back-merge.yaml` | after a release | Opens and merges `main` → `dev` |

Formatting is enforced by `dotnet format --verify-no-changes --severity warn`,
which reads `.editorconfig`. A lighter pass runs locally as a pre-commit hook
through Husky.Net, alongside a `commit-msg` hook checking the Conventional Commits
format. Run `dotnet tool restore` then `dotnet husky install` once per clone.

## Integration tests

Controller integration tests live under `Reward.Test/Integration`. They use a
`WebApplicationFactory`, PostgreSQL and Respawn. Each controller domain owns a
fixture and temporary database, allowing unrelated domains to run in parallel.
See [Tests](#tests) above and the detailed
[testing strategy](./docs/BACKEND_TESTING_STRATEGY.md).

## Setting up a new repository from this template

1. Create the repository **public** (SonarQube Cloud's free tier requires it).
2. Import the organisation into SonarQube Cloud and create the project, then:
   - **Branches**: delete the `dev` entry SonarQube Cloud created on its own,
     then rename the main branch from `main` to `dev` — the rename is refused
     while a branch of that name already exists. The free plan covers one
     long-lived branch, and `dev` is the one that matters (ADR-0005).
   - **Administration → Analysis method**: switch **Automatic Analysis off**.
     Left on, it competes with the scanner and every CI analysis fails.
   - **Administration → New code**: previous version (ADR-0005).
3. Add `SONAR_TOKEN` and `BOT_TOKEN` as secrets. `BOT_TOKEN`, not the default
   `GITHUB_TOKEN`: a pull request opened by the latter triggers no workflow, so
   the release pull request would never get a CI run.
4. Set `dev` as the default branch and protect both `dev` and `main`. Required
   checks: `Lint / dotnet format`, `Test / dotnet test`, `Build / dotnet build`,
   `Trivy Security Scan`, `GitHub Actions audit`, `Commitlint`,
   `SonarQube Cloud scan` (ADR-0040). The last one is skipped on Dependabot pull
   requests, which GitHub counts as a success. Keep "require linear history" **off**, or the merge
   commits this flow depends on become impossible.
5. Add one ruleset on `dev` and `main` allowing **merge commits** only, so the
   merge strategy is enforced rather than merely written down (ADR-0007). No
   bypass is needed. Disable squash and rebase merging in the repository
   settings too.
6. Enable auto-merge on the repository; the back-merge workflow uses it.
7. Rename the `Reward.*` projects to your service name, and update `/k:` and
   `/o:` in `.github/workflows/sonar.yaml`.
