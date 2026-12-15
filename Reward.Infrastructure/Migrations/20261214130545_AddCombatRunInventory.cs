using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Reward.Infrastructure.Migrations;

/// <inheritdoc />
public partial class AddCombatRunInventory : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Snapshots keep original instance IDs as historical data after permanent inventory deletion.
        migrationBuilder.DropForeignKey(
            name: "FK_equipment_snapshot_item_instance_item_instance_id",
            table: "equipment_snapshot"
        );

        migrationBuilder.DropForeignKey(
            name: "FK_item_snapshot_item_instance_item_instance_id",
            table: "item_snapshot"
        );

        migrationBuilder.DropForeignKey(
            name: "FK_run_item_state_item_instance_item_instance_id",
            table: "run_item_state"
        );

        migrationBuilder.DropIndex(
            name: "IX_item_snapshot_item_instance_id",
            table: "item_snapshot"
        );

        migrationBuilder.DropIndex(
            name: "IX_equipment_snapshot_item_instance_id",
            table: "equipment_snapshot"
        );

        migrationBuilder.AddColumn<int>(
            name: "base_damage",
            table: "item",
            type: "integer",
            nullable: false,
            defaultValue: 0
        );

        migrationBuilder.CreateTable(
            name: "run_consumable_use",
            columns: table => new
            {
                idempotency_key = table.Column<string>(
                    type: "character varying(200)",
                    maxLength: 200,
                    nullable: false
                ),
                run_inventory_session_id = table.Column<Guid>(type: "uuid", nullable: false),
                run_item_state_id = table.Column<Guid>(type: "uuid", nullable: false),
                remaining_quantity = table.Column<int>(type: "integer", nullable: false),
                created_at = table.Column<DateTimeOffset>(
                    type: "timestamp with time zone",
                    nullable: false
                ),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_run_consumable_use", x => x.idempotency_key);
                table.CheckConstraint(
                    "ck_run_consumable_use_remaining_quantity",
                    "remaining_quantity >= 0"
                );
                table.ForeignKey(
                    name: "FK_run_consumable_use_run_inventory_session_run_inventory_sess~",
                    column: x => x.run_inventory_session_id,
                    principalTable: "run_inventory_session",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade
                );
            }
        );

        migrationBuilder.AddCheckConstraint(
            name: "ck_item_base_damage",
            table: "item",
            sql: "base_damage >= 0"
        );

        migrationBuilder.CreateIndex(
            name: "IX_run_consumable_use_run_inventory_session_id",
            table: "run_consumable_use",
            column: "run_inventory_session_id"
        );

        migrationBuilder.AddForeignKey(
            name: "FK_run_item_state_item_instance_item_instance_id",
            table: "run_item_state",
            column: "item_instance_id",
            principalTable: "item_instance",
            principalColumn: "id",
            onDelete: ReferentialAction.SetNull
        );
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Old FKs cannot be restored once a referenced instance has been deleted.
        // Use a forward fix or restore a compatible backup before downgrading the schema (ADR-0036).
        migrationBuilder.DropForeignKey(
            name: "FK_run_item_state_item_instance_item_instance_id",
            table: "run_item_state"
        );

        migrationBuilder.DropTable(name: "run_consumable_use");

        migrationBuilder.DropCheckConstraint(name: "ck_item_base_damage", table: "item");

        migrationBuilder.DropColumn(name: "base_damage", table: "item");

        migrationBuilder.CreateIndex(
            name: "IX_item_snapshot_item_instance_id",
            table: "item_snapshot",
            column: "item_instance_id"
        );

        migrationBuilder.CreateIndex(
            name: "IX_equipment_snapshot_item_instance_id",
            table: "equipment_snapshot",
            column: "item_instance_id"
        );

        migrationBuilder.AddForeignKey(
            name: "FK_equipment_snapshot_item_instance_item_instance_id",
            table: "equipment_snapshot",
            column: "item_instance_id",
            principalTable: "item_instance",
            principalColumn: "id",
            onDelete: ReferentialAction.Restrict
        );

        migrationBuilder.AddForeignKey(
            name: "FK_item_snapshot_item_instance_item_instance_id",
            table: "item_snapshot",
            column: "item_instance_id",
            principalTable: "item_instance",
            principalColumn: "id",
            onDelete: ReferentialAction.Restrict
        );

        migrationBuilder.AddForeignKey(
            name: "FK_run_item_state_item_instance_item_instance_id",
            table: "run_item_state",
            column: "item_instance_id",
            principalTable: "item_instance",
            principalColumn: "id",
            onDelete: ReferentialAction.Restrict
        );
    }
}
