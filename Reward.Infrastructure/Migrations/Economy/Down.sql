DROP TRIGGER reward_hold_checked ON wallet_hold;
DROP TRIGGER reward_ledger_checked ON wallet_ledger_entry;
DROP TRIGGER reward_wallet_checked ON wallet;
DROP FUNCTION reward_check_wallet;
DROP TRIGGER reward_hold_changed ON wallet_hold;
DROP FUNCTION reward_change_hold;
DROP TRIGGER reward_entry_posted ON wallet_ledger_entry;
DROP FUNCTION reward_post_entry;
DROP TRIGGER reward_wallet_opened ON wallet;
DROP FUNCTION reward_open_wallet;
DROP FUNCTION reward_wallet_fact;
DROP TRIGGER tag_inventory_catalog ON inventory_evidence;
DROP FUNCTION reward_tag_inventory;
DO $$
DECLARE source text;
BEGIN
    FOREACH source IN ARRAY ARRAY['item','rarity','category','item_class_tag','class_tag','item_effect',
                                   'loot_table_entry','loot_rarity_rule','loot_table']
    LOOP
        EXECUTE format('DROP TRIGGER reward_catalog_changed ON %I',source);
    END LOOP;
END $$;
DROP TRIGGER reward_refresh_catalog ON reward_catalog_refresh;
DROP FUNCTION reward_publish_catalog;
DROP FUNCTION reward_mark_catalog;
DROP TABLE reward_catalog_refresh;
DROP FUNCTION reward_snapshot_catalog;
DROP TABLE reward_context_evidence;
