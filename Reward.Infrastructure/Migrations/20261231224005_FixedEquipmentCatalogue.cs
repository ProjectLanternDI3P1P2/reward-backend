using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Reward.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class FixedEquipmentCatalogue : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "item_type_snapshot",
                table: "reward_item",
                type: "text",
                nullable: false,
                defaultValue: ""
            );

            migrationBuilder.AddColumn<string>(
                name: "item_visual_key_snapshot",
                table: "reward_item",
                type: "text",
                nullable: false,
                defaultValue: ""
            );

            migrationBuilder.AddColumn<string>(
                name: "catalogue_code",
                table: "item",
                type: "character varying(96)",
                maxLength: 96,
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "visual_key",
                table: "item",
                type: "character varying(48)",
                maxLength: 48,
                nullable: false,
                defaultValue: ""
            );

            migrationBuilder.CreateIndex(
                name: "IX_item_catalogue_code",
                table: "item",
                column: "catalogue_code"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(name: "IX_item_catalogue_code", table: "item");

            migrationBuilder.DropColumn(name: "item_type_snapshot", table: "reward_item");

            migrationBuilder.DropColumn(name: "item_visual_key_snapshot", table: "reward_item");

            migrationBuilder.DropColumn(name: "catalogue_code", table: "item");

            migrationBuilder.DropColumn(name: "visual_key", table: "item");
        }
    }
}
