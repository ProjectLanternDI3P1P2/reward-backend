using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Reward.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class CombatRewardConfirmations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "combat_reward_confirmations",
                columns: table => new
                {
                    CombatId = table.Column<Guid>(type: "uuid", nullable: false),
                    MessageId = table.Column<Guid>(type: "uuid", nullable: false),
                    ConfirmedAt = table.Column<DateTimeOffset>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    Payload = table.Column<byte[]>(type: "bytea", nullable: false),
                    PublishedAt = table.Column<DateTimeOffset>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_combat_reward_confirmations", x => x.CombatId);
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_combat_reward_confirmations_ConfirmedAt_CombatId",
                table: "combat_reward_confirmations",
                columns: new[] { "ConfirmedAt", "CombatId" },
                filter: "\"PublishedAt\" IS NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_combat_reward_confirmations_MessageId",
                table: "combat_reward_confirmations",
                column: "MessageId",
                unique: true
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "combat_reward_confirmations");
        }
    }
}
