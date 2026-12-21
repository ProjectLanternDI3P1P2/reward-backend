using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Reward.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddInventoryFlasks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_item_instance_quantity",
                table: "item_instance"
            );

            migrationBuilder.AddColumn<Guid>(
                name: "flasks_run_id",
                table: "inventory",
                type: "uuid",
                nullable: true
            );

            migrationBuilder.AddCheckConstraint(
                name: "ck_item_instance_quantity",
                table: "item_instance",
                sql: "quantity >= 0"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_item_instance_quantity",
                table: "item_instance"
            );

            migrationBuilder.DropColumn(name: "flasks_run_id", table: "inventory");

            // The previous version knows no empty flask: it leaves the bag, as at zero before.
            migrationBuilder.Sql("DELETE FROM item_instance WHERE quantity = 0;");

            migrationBuilder.AddCheckConstraint(
                name: "ck_item_instance_quantity",
                table: "item_instance",
                sql: "quantity > 0"
            );
        }
    }
}
