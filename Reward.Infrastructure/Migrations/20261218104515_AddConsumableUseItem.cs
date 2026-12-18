using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Reward.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddConsumableUseItem : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "item_id",
                table: "consumable_use",
                type: "uuid",
                nullable: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_consumable_use_item_id",
                table: "consumable_use",
                column: "item_id"
            );

            migrationBuilder.AddForeignKey(
                name: "FK_consumable_use_item_item_id",
                table: "consumable_use",
                column: "item_id",
                principalTable: "item",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_consumable_use_item_item_id",
                table: "consumable_use"
            );

            migrationBuilder.DropIndex(name: "IX_consumable_use_item_id", table: "consumable_use");

            migrationBuilder.DropColumn(name: "item_id", table: "consumable_use");
        }
    }
}
