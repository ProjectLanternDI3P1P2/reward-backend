-- Stop rather than discard facts that cannot be represented in the prior schema.
DO $$ BEGIN
    IF EXISTS (SELECT FROM inventory_evidence WHERE run_id IS NULL)
       OR EXISTS (SELECT FROM reward_enemy_settlement)
       OR EXISTS (SELECT FROM inventory_use_receipts WHERE action_id IS NOT NULL AND action_id<>use_id)
       OR EXISTS (SELECT FROM wallet_ledger_entry WHERE origin_kind IS NOT NULL OR hero_id IS NOT NULL
                   OR run_id IS NOT NULL OR combat_id IS NOT NULL) THEN
        RAISE EXCEPTION 'Archive and reconcile the new inventory and wallet facts before rollback';
    END IF;
END $$;
DROP TRIGGER sync_inventory_catalog ON inventory_evidence;
DROP FUNCTION reward_sync_catalog;
DROP TRIGGER reward_ledger_no_delete ON wallet_ledger_entry;
DROP FUNCTION reward_protect_entry;
DROP TRIGGER reward_wallet_origin ON reward_context_evidence;
DROP FUNCTION reward_ledger_origin;
DROP TABLE reward_enemy_settlement;
DROP INDEX ix_inventory_gear_time;
ALTER TABLE inventory_evidence DROP CONSTRAINT ck_inventory_scope;
ALTER TABLE inventory_evidence ALTER COLUMN run_id SET NOT NULL;
ALTER TABLE inventory_use_receipts DROP COLUMN action_id;
DROP INDEX ix_inventory_latest_run;
ALTER TABLE inventory_run_evidence DROP COLUMN started_at;
