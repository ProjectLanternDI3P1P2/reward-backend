-- R09 and R11 have no run or hero anchor. The outbox retains the exact facts
-- after acknowledgement so a retry uses the original ID, instant and payload.
CREATE TABLE reward_context_evidence (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    transaction_id uuid NOT NULL UNIQUE,
    correlation_id uuid NOT NULL,
    occurred_at timestamptz NOT NULL,
    kind text NOT NULL CHECK (kind IN ('R09','R11')),
    body jsonb NOT NULL,
    catalog_version bigint UNIQUE,
    ledger_seq bigint,
    attempts integer NOT NULL DEFAULT 0,
    published_at timestamptz,
    CHECK ((kind='R09' AND catalog_version IS NOT NULL AND ledger_seq IS NULL)
        OR (kind='R11' AND ledger_seq IS NOT NULL AND catalog_version IS NULL))
);
CREATE UNIQUE INDEX ux_reward_wallet_sequence ON reward_context_evidence(correlation_id,ledger_seq)
    WHERE kind='R11';
CREATE INDEX ix_reward_context_pending ON reward_context_evidence(attempts,occurred_at,id)
    WHERE published_at IS NULL;
