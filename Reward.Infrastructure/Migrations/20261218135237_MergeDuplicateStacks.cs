using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Reward.Infrastructure.Migrations
{
    /// <summary>
    /// Each loot used to open a new stack: puts the units of the same stackable item in the same
    /// bag into its oldest stack, the only one a bag now holds. Stacks that are reserved,
    /// equipped, listed, traded or transferred are left alone.
    /// </summary>
    public partial class MergeDuplicateStacks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Never loses a unit: a bag that held more than 32 keeps them all in the one stack.
            // Runs and recorded uses lose their link to a removed stack, as when it is used up:
            // linked to the kept one, a run would hold the same stack twice.
            migrationBuilder.Sql(
                """
                CREATE TEMP TABLE ranked_stack ON COMMIT DROP AS
                SELECT
                    instance.id,
                    FIRST_VALUE(instance.id) OVER (bag_item ORDER BY instance.created_at, instance.id) AS oldest_id,
                    SUM(instance.quantity) OVER bag_item AS total
                FROM item_instance instance
                JOIN item ON item.id = instance.item_id
                WHERE item.stackable
                    AND instance.status = 'AVAILABLE'
                    AND NOT EXISTS (SELECT 1 FROM equipment x WHERE x.item_instance_id = instance.id)
                    AND NOT EXISTS (SELECT 1 FROM marketplace_listing x WHERE x.item_instance_id = instance.id)
                    AND NOT EXISTS (SELECT 1 FROM trade_item x WHERE x.item_instance_id = instance.id)
                    AND NOT EXISTS (SELECT 1 FROM ownership_transfer x WHERE x.item_instance_id = instance.id)
                WINDOW bag_item AS (PARTITION BY instance.inventory_id, instance.item_id);

                UPDATE item_instance x
                SET quantity = r.total, updated_at = now()
                FROM ranked_stack r
                WHERE x.id = r.id AND r.id = r.oldest_id AND x.quantity <> r.total;

                UPDATE reward_item x
                SET item_instance_id = r.oldest_id
                FROM ranked_stack r
                WHERE x.item_instance_id = r.id AND r.id <> r.oldest_id;

                DELETE FROM item_instance x USING ranked_stack r WHERE x.id = r.id AND r.id <> r.oldest_id;
                """
            );
        }

        /// <summary>Nothing to undo: a merged stack is valid for the previous version too.</summary>
        protected override void Down(MigrationBuilder migrationBuilder) { }
    }
}
