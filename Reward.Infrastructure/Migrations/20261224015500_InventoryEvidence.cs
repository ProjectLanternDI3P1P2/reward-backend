using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Reward.Infrastructure.Persistence;

namespace Reward.Infrastructure.Migrations;

[DbContext(typeof(RewardDbContext))]
[Migration("20261224015500_InventoryEvidence")]
public sealed class InventoryEvidence : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        migrationBuilder.Sql(
            """
            CREATE TABLE inventory_run_evidence (
                run_id uuid NOT NULL, hero_id uuid NOT NULL, player_id uuid,
                closed_revision integer NOT NULL DEFAULT 0, closed_at timestamptz,
                complete boolean NOT NULL DEFAULT true, PRIMARY KEY (run_id,hero_id)
            );
            CREATE TABLE inventory_use_receipts (
                use_id uuid PRIMARY KEY, key text UNIQUE NOT NULL, run_id uuid NOT NULL,
                hero_id uuid NOT NULL, player_id uuid NOT NULL, item_ref uuid NOT NULL,
                combat_id uuid, remaining integer NOT NULL, applied_at timestamptz NOT NULL,
                effects jsonb NOT NULL
            );
            -- This ledger also serves as a durable, independently dispatched outbox.
            CREATE TABLE inventory_evidence (
                id uuid PRIMARY KEY, transaction_id uuid NOT NULL, run_id uuid NOT NULL,
                hero_id uuid NOT NULL, player_id uuid NOT NULL, kind text NOT NULL,
                occurred_at timestamptz NOT NULL, body jsonb NOT NULL,
                attempts integer NOT NULL DEFAULT 0, published_at timestamptz,
                FOREIGN KEY (run_id,hero_id) REFERENCES inventory_run_evidence
            );
            CREATE INDEX ix_inventory_stream ON inventory_evidence(run_id,hero_id,kind);
            CREATE UNIQUE INDEX ix_inventory_once ON inventory_evidence(run_id,hero_id,kind) WHERE kind IN ('R08','R15');
            CREATE INDEX ix_inventory_pending ON inventory_evidence(attempts,occurred_at,id) WHERE published_at IS NULL;
            """
        );

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.Sql(
            """
            DROP TABLE inventory_evidence;
            DROP TABLE inventory_use_receipts;
            DROP TABLE inventory_run_evidence;
            """
        );
}
