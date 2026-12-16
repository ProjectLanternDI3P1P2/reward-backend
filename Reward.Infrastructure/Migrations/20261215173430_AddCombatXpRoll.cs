using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Reward.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddCombatXpRoll : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "combat_xp_roll",
                columns: table => new
                {
                    combat_id = table.Column<Guid>(type: "uuid", nullable: false),
                    run_id = table.Column<Guid>(type: "uuid", nullable: false),
                    occurred_at_utc = table.Column<DateTimeOffset>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    amount = table.Column<long>(type: "bigint", nullable: false),
                    formula_version = table.Column<int>(type: "integer", nullable: false),
                    message_id = table.Column<Guid>(type: "uuid", nullable: false),
                    payload = table.Column<byte[]>(type: "bytea", nullable: false),
                    published_at_utc = table.Column<DateTimeOffset>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_combat_xp_roll", x => x.combat_id);
                    table.CheckConstraint("ck_combat_xp_roll_amount", "amount > 0");
                    table.CheckConstraint("ck_combat_xp_roll_version", "formula_version > 0");
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_combat_xp_roll_message_id",
                table: "combat_xp_roll",
                column: "message_id",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_combat_xp_roll_occurred_at_utc_combat_id",
                table: "combat_xp_roll",
                columns: new[] { "occurred_at_utc", "combat_id" },
                filter: "published_at_utc IS NULL"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "combat_xp_roll");
        }
    }
}
