using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Reward.Infrastructure.Migrations
{
    /// <summary>
    /// Each loot used to open a new stack: groups the units of the same stackable item in the
    /// same bag into stacks of 16, the oldest first. Stacks that are reserved, equipped, listed,
    /// traded or transferred are left alone.
    /// </summary>
    public partial class MergeDuplicateStacks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Never loses a unit: when a bag has too few stacks to hold the total by 16, the last
            // one keeps the rest. Runs and recorded uses lose their link to a removed stack, as
            // when it is used up: linked to the kept one, a run would hold the same stack twice.
            migrationBuilder.Sql(
                """
                CREATE TEMP TABLE ranked_stack ON COMMIT DROP AS
                SELECT
                    id,
                    position,
                    oldest_id,
                    total,
                    LEAST(CEIL(total / 16.0)::int, stacks) AS kept
                FROM (
                    SELECT
                        instance.id,
                        ROW_NUMBER() OVER (bag_item ORDER BY instance.created_at, instance.id)::int AS position,
                        FIRST_VALUE(instance.id) OVER (bag_item ORDER BY instance.created_at, instance.id) AS oldest_id,
                        SUM(instance.quantity) OVER bag_item AS total,
                        COUNT(*) OVER bag_item::int AS stacks
                    FROM item_instance instance
                    JOIN item ON item.id = instance.item_id
                    WHERE item.stackable
                        AND instance.status = 'AVAILABLE'
                        AND NOT EXISTS (SELECT 1 FROM equipment x WHERE x.item_instance_id = instance.id)
                        AND NOT EXISTS (SELECT 1 FROM marketplace_listing x WHERE x.item_instance_id = instance.id)
                        AND NOT EXISTS (SELECT 1 FROM trade_item x WHERE x.item_instance_id = instance.id)
                        AND NOT EXISTS (SELECT 1 FROM ownership_transfer x WHERE x.item_instance_id = instance.id)
                    WINDOW bag_item AS (PARTITION BY instance.inventory_id, instance.item_id)
                ) stack
                WHERE stacks > 1;

                UPDATE item_instance x
                SET quantity = CASE WHEN r.position < r.kept THEN 16 ELSE r.total - 16 * (r.kept - 1) END,
                    updated_at = now()
                FROM ranked_stack r
                WHERE x.id = r.id AND r.position <= r.kept;

                UPDATE reward_item x
                SET item_instance_id = r.oldest_id
                FROM ranked_stack r
                WHERE x.item_instance_id = r.id AND r.position > r.kept;

                DELETE FROM item_instance x USING ranked_stack r WHERE x.id = r.id AND r.position > r.kept;
                """
            );
        }

        /// <summary>Nothing to undo: a merged stack is valid for the previous version too.</summary>
        protected override void Down(MigrationBuilder migrationBuilder) { }
    }
}
