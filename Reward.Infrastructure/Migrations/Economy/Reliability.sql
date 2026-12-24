-- Dungeon's actual boundaries do not depend on the presence of a flask.
ALTER TABLE inventory_run_evidence ADD COLUMN started_at timestamptz;
CREATE INDEX ix_inventory_latest_run ON inventory_run_evidence(hero_id, started_at DESC, run_id DESC)
    WHERE started_at IS NOT NULL;
ALTER TABLE inventory_use_receipts ADD COLUMN action_id uuid;
-- Before this migration the validator required action_id = use_id for every combat debit.
UPDATE inventory_use_receipts SET action_id=use_id WHERE combat_id IS NOT NULL;
ALTER TABLE inventory_evidence ALTER COLUMN run_id DROP NOT NULL;
ALTER TABLE inventory_evidence ADD CONSTRAINT ck_inventory_scope CHECK (run_id IS NOT NULL OR kind='R06');
CREATE INDEX ix_inventory_gear_time ON inventory_evidence(hero_id,occurred_at) WHERE kind='R06';
CREATE TABLE reward_enemy_settlement (
    run_id uuid NOT NULL, enemy_id uuid NOT NULL, combat_id uuid, loot_table_id uuid NOT NULL,
    enemy_type text NOT NULL, recipients text[] NOT NULL,
    full_inventory_hero_ids uuid[] NOT NULL DEFAULT '{}', PRIMARY KEY(run_id,enemy_id)
);

-- Keep the posted accounting category separate from the gameplay origin. Nothing
-- here manufactures an origin from an operation key, a delta, or a transfer.
CREATE FUNCTION reward_ledger_origin() RETURNS trigger LANGUAGE plpgsql AS $$
DECLARE entry wallet_ledger_entry%ROWTYPE;
BEGIN
    SELECT * INTO entry FROM wallet_ledger_entry WHERE id=NEW.transaction_id;
    IF FOUND THEN
        NEW.body := NEW.body || jsonb_strip_nulls(jsonb_build_object(
            'origin_kind',nullif(lower(btrim(entry.origin_kind)),''),
            'hero_id',entry.hero_id,'run_id',entry.run_id,'combat_id',entry.combat_id));
    END IF;
    RETURN NEW;
END $$;
CREATE TRIGGER reward_wallet_origin BEFORE INSERT ON reward_context_evidence
    FOR EACH ROW WHEN (NEW.kind='R11' AND NEW.body->>'kind' IN ('credit','debit','reversal'))
    EXECUTE FUNCTION reward_ledger_origin();

CREATE FUNCTION reward_protect_entry() RETURNS trigger LANGUAGE plpgsql AS $$
BEGIN
    RAISE EXCEPTION 'A posted wallet entry must be reversed, never deleted';
END $$;
CREATE TRIGGER reward_ledger_no_delete BEFORE DELETE ON wallet_ledger_entry
    FOR EACH ROW EXECUTE FUNCTION reward_protect_entry();

-- A grant in the same transaction as a catalogue edit must see that version.
-- The deferred trigger skips an unchanged snapshot when the transaction commits.
CREATE FUNCTION reward_sync_catalog() RETURNS trigger LANGUAGE plpgsql AS $$
BEGIN
    IF EXISTS (SELECT FROM reward_catalog_refresh WHERE change_id=txid_current()) THEN
        PERFORM reward_snapshot_catalog();
    END IF;
    RETURN NEW;
END $$;
-- PostgreSQL runs this BEFORE trigger ahead of tag_inventory_catalog by name.
CREATE TRIGGER sync_inventory_catalog BEFORE INSERT ON inventory_evidence
    FOR EACH ROW WHEN (NEW.kind IN ('R02','R06','R07','R08')) EXECUTE FUNCTION reward_sync_catalog();
