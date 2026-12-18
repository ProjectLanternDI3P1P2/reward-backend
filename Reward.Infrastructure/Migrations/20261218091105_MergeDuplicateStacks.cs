using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Reward.Infrastructure.Migrations
{
    /// <summary>
    /// Each loot used to open a new stack: merges the stacks of the same stackable item in the
    /// same bag into the oldest one. Stacks that are reserved, equipped, listed, traded or
    /// transferred are left alone.
    /// </summary>
    public partial class MergeDuplicateStacks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                CREATE TEMP TABLE merged_stack ON COMMIT DROP AS
                SELECT id, kept_id, quantity
                FROM (
                    SELECT
                        instance.id,
                        instance.quantity,
                        FIRST_VALUE(instance.id) OVER (
                            PARTITION BY instance.inventory_id, instance.item_id
                            ORDER BY instance.created_at, instance.id
                        ) AS kept_id
                    FROM item_instance instance
                    JOIN item ON item.id = instance.item_id
                    WHERE item.stackable
                        AND instance.status = 'AVAILABLE'
                        AND NOT EXISTS (SELECT 1 FROM equipment x WHERE x.item_instance_id = instance.id)
                        AND NOT EXISTS (SELECT 1 FROM marketplace_listing x WHERE x.item_instance_id = instance.id)
                        AND NOT EXISTS (SELECT 1 FROM trade_item x WHERE x.item_instance_id = instance.id)
                        AND NOT EXISTS (SELECT 1 FROM ownership_transfer x WHERE x.item_instance_id = instance.id)
                ) stack
                WHERE id <> kept_id;

                UPDATE item_instance kept
                SET quantity = kept.quantity + merged.quantity, updated_at = now()
                FROM (SELECT kept_id, SUM(quantity)::int AS quantity FROM merged_stack GROUP BY kept_id) merged
                WHERE kept.id = merged.kept_id;

                UPDATE reward_item x SET item_instance_id = m.kept_id FROM merged_stack m WHERE x.item_instance_id = m.id;
                UPDATE consumable_use x SET item_instance_id = m.kept_id FROM merged_stack m WHERE x.item_instance_id = m.id;
                UPDATE run_item_state x SET item_instance_id = m.kept_id FROM merged_stack m WHERE x.item_instance_id = m.id;

                DELETE FROM item_instance x USING merged_stack m WHERE x.id = m.id;
                """
            );
        }

        /// <summary>Nothing to undo: a merged stack is valid for the previous version too.</summary>
        protected override void Down(MigrationBuilder migrationBuilder) { }
    }
}
