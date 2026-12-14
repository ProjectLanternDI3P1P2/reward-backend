using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Reward.Infrastructure.Migrations;

/// <inheritdoc />
public partial class AddCatalogueItemEffects : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "item_effect",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                item_id = table.Column<Guid>(type: "uuid", nullable: false),
                effect_code = table.Column<int>(type: "integer", nullable: false),
                value_type = table.Column<int>(type: "integer", nullable: false),
                value = table.Column<decimal>(
                    type: "numeric(18,2)",
                    precision: 18,
                    scale: 2,
                    nullable: false
                ),
                duration_turns = table.Column<int>(type: "integer", nullable: false),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_item_effect", x => x.id);
                table.CheckConstraint(
                    "ck_item_effect_valid",
                    "(effect_code IN (1, 2) AND value_type IN (1, 2) AND value > 0 AND value <> 'NaN'::numeric AND duration_turns = 0)\nOR (effect_code IN (3, 4, 5) AND value_type IN (1, 2) AND value > 0 AND value <> 'NaN'::numeric AND duration_turns > 0)\nOR (effect_code = 6 AND value_type = 0 AND value = 0 AND duration_turns = 0)"
                );
                table.ForeignKey(
                    name: "FK_item_effect_item_item_id",
                    column: x => x.item_id,
                    principalTable: "item",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade
                );
            }
        );

        migrationBuilder.CreateIndex(
            name: "IX_item_effect_item_id",
            table: "item_effect",
            column: "item_id"
        );
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "item_effect");
    }
}
