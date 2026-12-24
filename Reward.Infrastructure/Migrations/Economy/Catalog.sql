-- One stable, ordered snapshot for every effective version. Opening old
-- databases with no catalogue creates no seed data. Legacy version 1 was
-- a placeholder in unversioned inventory events and cannot certify a rate.
CREATE FUNCTION reward_snapshot_catalog() RETURNS void LANGUAGE plpgsql SET timezone='UTC' AS $$
DECLARE
    snapshot jsonb;
    previous jsonb;
    version_no bigint;
    instant timestamptz;
    publication uuid := gen_random_uuid();
BEGIN
    PERFORM pg_advisory_xact_lock(9302,9);
    SELECT catalog_version,body->'items' INTO version_no,previous FROM reward_context_evidence
        WHERE kind='R09' ORDER BY catalog_version DESC LIMIT 1;

    WITH classes AS (
        SELECT t.item_id,jsonb_agg(DISTINCT lower(c.label) ORDER BY lower(c.label)) AS codes
        FROM item_class_tag t JOIN class_tag c ON c.id=t.class_tag_id GROUP BY t.item_id
    ), effects AS (
        SELECT e.item_id,jsonb_agg(DISTINCT lower(e.effect_code) ORDER BY lower(e.effect_code)) AS codes,
            jsonb_agg(jsonb_build_object('effect_code',lower(e.effect_code),'value_type',lower(e.value_type),
                'value',e.value,'duration_turns',e.duration_turns)
                ORDER BY e.effect_code,e.value_type,e.value,e.duration_turns) AS details
        FROM item_effect e GROUP BY e.item_id
    ), obtainable AS (
        SELECT DISTINCT e.item_id FROM loot_table_entry e
        JOIN loot_rarity_rule r ON r.id=e.loot_rarity_rule_id
        JOIN loot_table t ON t.id=r.loot_table_id
        WHERE e.weight>0 AND r.weight>0 AND t.draw_count>0
          AND (t.source_type IN ('MONSTER','BOSS') OR (t.source_type='CHEST' AND t.floor IS NOT NULL))
    )
    SELECT coalesce(jsonb_agg(jsonb_build_object(
        'item_definition_id',i.id,'class_codes',coalesce(tags.codes,'[]'::jsonb),
        'rarity',lower(r.label),'rarity_order',r.rank,'category',lower(c.label),
        'effect_codes',coalesce(e.codes,'[]'::jsonb),'effects',coalesce(e.details,'[]'::jsonb),
        'level_required',i.level_required,'accessible',o.item_id IS NOT NULL
    ) ORDER BY i.id),'[]'::jsonb) INTO snapshot
    FROM item i JOIN rarity r ON r.id=i.rarity_id JOIN category c ON c.id=i.category_id
    LEFT JOIN classes tags ON tags.item_id=i.id LEFT JOIN effects e ON e.item_id=i.id
    LEFT JOIN obtainable o ON o.item_id=i.id;

    IF snapshot=coalesce(previous,'[]'::jsonb) THEN RETURN; END IF;
    version_no := coalesce(version_no,1)+1;
    instant := clock_timestamp();
    INSERT INTO reward_context_evidence(transaction_id,correlation_id,occurred_at,kind,catalog_version,body)
    VALUES (publication,publication,instant,'R09',version_no,jsonb_build_object(
        'event','R09','version',version_no::text,'valid_from',instant,'items',snapshot));
END $$;

-- A multi-statement seed or rebalance creates one version on commit. Do
-- not serialize partial tables after each item, or emit on rolled-back edits.
CREATE TABLE reward_catalog_refresh (change_id bigint PRIMARY KEY);
CREATE FUNCTION reward_mark_catalog() RETURNS trigger LANGUAGE plpgsql AS $$
BEGIN
    INSERT INTO reward_catalog_refresh VALUES (txid_current()) ON CONFLICT DO NOTHING;
    RETURN NULL;
END $$;
CREATE FUNCTION reward_publish_catalog() RETURNS trigger LANGUAGE plpgsql AS $$
BEGIN
    PERFORM reward_snapshot_catalog();
    DELETE FROM reward_catalog_refresh WHERE change_id=NEW.change_id;
    RETURN NULL;
END $$;
CREATE CONSTRAINT TRIGGER reward_refresh_catalog AFTER INSERT ON reward_catalog_refresh
    DEFERRABLE INITIALLY DEFERRED FOR EACH ROW EXECUTE FUNCTION reward_publish_catalog();
DO $$
DECLARE source text;
BEGIN
    FOREACH source IN ARRAY ARRAY['item','rarity','category','item_class_tag','class_tag','item_effect',
                                   'loot_table_entry','loot_rarity_rule','loot_table']
    LOOP
        EXECUTE format('CREATE TRIGGER reward_catalog_changed AFTER INSERT OR UPDATE OR DELETE OR TRUNCATE
            ON %I FOR EACH STATEMENT EXECUTE FUNCTION reward_mark_catalog()',source);
    END LOOP;
END $$;
SELECT reward_snapshot_catalog();

-- Capture the effective version alongside each new inventory fact. Historical
-- rows retain their original unverified version, even during a broker replay.
CREATE FUNCTION reward_tag_inventory() RETURNS trigger LANGUAGE plpgsql AS $$
DECLARE version_no bigint;
BEGIN
    SELECT max(catalog_version) INTO version_no FROM reward_context_evidence WHERE kind='R09';
    IF version_no IS NOT NULL THEN
        NEW.body := jsonb_set(NEW.body,'{catalog_version}',to_jsonb(version_no));
    END IF;
    RETURN NEW;
END $$;
CREATE TRIGGER tag_inventory_catalog BEFORE INSERT ON inventory_evidence
    FOR EACH ROW WHEN (NEW.kind IN ('R02','R06','R07','R08')) EXECUTE FUNCTION reward_tag_inventory();
