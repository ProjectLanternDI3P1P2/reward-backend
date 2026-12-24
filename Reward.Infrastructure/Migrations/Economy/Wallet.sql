-- R11 observes committed wallet operations. These triggers never credit an
-- account or debit it. The owning service still performs both the ledger
-- insert and its balance update in one transaction, in either statement order.
CREATE FUNCTION reward_wallet_fact(
    wallet_key uuid, entry_id uuid, operation text, delta bigint, held_change bigint,
    origin text, source_key uuid, reversed_id uuid, instant timestamptz
) RETURNS void LANGUAGE plpgsql AS $$
DECLARE
    w wallet%ROWTYPE;
    prior reward_context_evidence%ROWTYPE;
    next_seq bigint;
    gross bigint;
    held bigint;
BEGIN
    SELECT * INTO w FROM wallet WHERE id=wallet_key FOR UPDATE;
    IF NOT FOUND THEN RETURN; END IF;
    SELECT * INTO prior FROM reward_context_evidence
        WHERE kind='R11' AND correlation_id=wallet_key ORDER BY ledger_seq DESC LIMIT 1;
    IF operation='opening' THEN
        next_seq := 1;
        gross := (w.balance*100)::bigint;
        SELECT coalesce(sum(amount)*100,0)::bigint INTO held FROM wallet_hold
            WHERE wallet_id=w.id AND upper(status)='HELD';
    ELSE
        IF prior.ledger_seq IS NULL OR prior.body->>'owner_id'<>w.owner_id::text THEN
            RAISE EXCEPTION 'Missing opening for this wallet owner';
        END IF;
        next_seq := prior.ledger_seq+1;
        gross := (prior.body->>'balance_after_minor')::bigint+delta;
        held := (prior.body->>'held_after_minor')::bigint+held_change;
    END IF;
    IF gross<held OR held<0 THEN
        RAISE EXCEPTION 'Invalid balance or reservation amount';
    END IF;
    IF reversed_id IS NOT NULL AND (NOT EXISTS (
        SELECT FROM wallet_ledger_entry original WHERE original.id=reversed_id
            AND original.wallet_id=wallet_key AND original.reversal_of IS NULL
            AND original.delta*100=-reward_wallet_fact.delta
    ) OR EXISTS (
        SELECT FROM reward_context_evidence WHERE kind='R11' AND correlation_id=wallet_key
            AND body->>'reversal_of'=reversed_id::text
    )) THEN RAISE EXCEPTION 'Invalid or repeated wallet reversal'; END IF;

    INSERT INTO reward_context_evidence(transaction_id,correlation_id,kind,ledger_seq,occurred_at,body)
    VALUES (entry_id,w.id,'R11',next_seq,instant,jsonb_strip_nulls(jsonb_build_object(
        'event','R11','wallet_id',w.id,'owner_kind','player','owner_id',w.owner_id,
        'transaction_id',entry_id,'ledger_seq',next_seq,'currency','gold','scale',2,
        'kind',operation,'status','posted','delta_minor',delta,
        'balance_after_minor',gross,'held_after_minor',held,'transaction_source',origin,
        'source_id',source_key,'reversal_of',reversed_id
    )));
END $$;

-- Existing balances define a baseline at installation, never a gameplay gain.
SELECT reward_wallet_fact(id,gen_random_uuid(),'opening',0,0,'opening',NULL,NULL,clock_timestamp()) FROM wallet;

CREATE FUNCTION reward_open_wallet() RETURNS trigger LANGUAGE plpgsql AS $$
BEGIN
    PERFORM reward_wallet_fact(NEW.id,gen_random_uuid(),'opening',0,0,'opening',NULL,NULL,clock_timestamp());
    RETURN NULL;
END $$;
CREATE TRIGGER reward_wallet_opened AFTER INSERT ON wallet FOR EACH ROW EXECUTE FUNCTION reward_open_wallet();

CREATE FUNCTION reward_post_entry() RETURNS trigger LANGUAGE plpgsql AS $$
DECLARE origin text := lower(coalesce(NEW.transaction_source,'unknown'));
BEGIN
    IF NEW.delta=0 THEN RAISE EXCEPTION 'A wallet ledger entry requires a nonzero delta'; END IF;
    IF NEW.reversal_of IS NOT NULL THEN
        origin := 'reversal';
    ELSIF origin NOT IN ('gameplay','purchase','consumption','transfer') THEN
        origin := 'unknown';
    END IF;
    PERFORM reward_wallet_fact(NEW.wallet_id,NEW.id,
        CASE WHEN NEW.reversal_of IS NOT NULL THEN 'reversal'
             WHEN NEW.delta>0 THEN 'credit' ELSE 'debit' END,
        (NEW.delta*100)::bigint,0,origin,NEW.source_id,NEW.reversal_of,NEW.created_at);
    IF NEW.operation_key<>'' AND EXISTS (
        SELECT FROM wallet_ledger_entry WHERE wallet_id=NEW.wallet_id AND id<>NEW.id
            AND operation_key=NEW.operation_key
    ) THEN RAISE EXCEPTION 'Repeated wallet operation key'; END IF;
    RETURN NULL;
END $$;
CREATE TRIGGER reward_entry_posted AFTER INSERT ON wallet_ledger_entry
    FOR EACH ROW EXECUTE FUNCTION reward_post_entry();

CREATE FUNCTION reward_change_hold() RETURNS trigger LANGUAGE plpgsql AS $$
DECLARE change bigint := 0;
BEGIN
    IF TG_OP='UPDATE' AND NEW.wallet_id<>OLD.wallet_id THEN
        RAISE EXCEPTION 'Cannot move a reservation between wallets';
    END IF;
    IF TG_OP<>'DELETE' AND upper(NEW.status)='HELD' THEN change := (NEW.amount*100)::bigint; END IF;
    IF TG_OP<>'INSERT' AND upper(OLD.status)='HELD' THEN change := change-(OLD.amount*100)::bigint; END IF;
    IF change<>0 THEN
        PERFORM reward_wallet_fact(coalesce(NEW.wallet_id,OLD.wallet_id),gen_random_uuid(),
            CASE WHEN change>0 THEN 'hold' ELSE 'release' END,
            0,change,'reservation',coalesce(NEW.id,OLD.id),NULL,clock_timestamp());
    END IF;
    RETURN NULL;
END $$;
CREATE TRIGGER reward_hold_changed AFTER INSERT OR UPDATE OR DELETE ON wallet_hold
    FOR EACH ROW EXECUTE FUNCTION reward_change_hold();

-- A transaction may update either side first. Refuse publication of a
-- fictitious balance if the ledger and the stored balance disagree at commit.
CREATE FUNCTION reward_check_wallet() RETURNS trigger LANGUAGE plpgsql AS $$
DECLARE wallet_key uuid;
BEGIN
    IF TG_TABLE_NAME='wallet_ledger_entry' AND TG_OP='UPDATE' AND NEW IS DISTINCT FROM OLD THEN
        RAISE EXCEPTION 'Reverse a posted wallet entry instead of editing it';
    END IF;
    IF TG_TABLE_NAME='wallet' THEN wallet_key:=NEW.id; ELSE wallet_key:=NEW.wallet_id; END IF;
    IF EXISTS (
        SELECT FROM wallet w
        LEFT JOIN LATERAL (
            SELECT body FROM reward_context_evidence WHERE kind='R11' AND correlation_id=w.id
                ORDER BY ledger_seq DESC LIMIT 1
        ) fact ON true
        WHERE w.id=wallet_key AND (
            fact.body->>'owner_id' IS DISTINCT FROM w.owner_id::text
            OR (fact.body->>'balance_after_minor')::bigint IS DISTINCT FROM (100*w.balance)::bigint
            OR (fact.body->>'held_after_minor')::bigint>w.balance*100
        )
    ) THEN RAISE EXCEPTION 'Wallet and ledger disagree'; END IF;
    RETURN NULL;
END $$;
CREATE CONSTRAINT TRIGGER reward_wallet_checked AFTER UPDATE ON wallet
    DEFERRABLE INITIALLY DEFERRED FOR EACH ROW EXECUTE FUNCTION reward_check_wallet();
CREATE CONSTRAINT TRIGGER reward_ledger_checked AFTER INSERT OR UPDATE ON wallet_ledger_entry
    DEFERRABLE INITIALLY DEFERRED FOR EACH ROW EXECUTE FUNCTION reward_check_wallet();
CREATE CONSTRAINT TRIGGER reward_hold_checked AFTER INSERT OR UPDATE ON wallet_hold
    DEFERRABLE INITIALLY DEFERRED FOR EACH ROW EXECUTE FUNCTION reward_check_wallet();
