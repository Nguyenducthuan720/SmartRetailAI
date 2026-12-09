-- Consolidated schema for SmartRetailAI (15 core tables, RLS policies, triggers, functions, and analytics view).
-- Apply to a new database with: psql -X -v ON_ERROR_STOP=1 -d smartretail -f database/001-schema.sql
BEGIN;
CREATE SCHEMA retail;
SET LOCAL search_path = retail, pg_catalog;

CREATE TABLE tenant (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    name text NOT NULL CHECK (btrim(name) <> '')
);

-- subject identifies a verified login. An account may belong to several tenants.
CREATE TABLE member (
    tenant_id uuid NOT NULL REFERENCES tenant,
    subject uuid NOT NULL,
    is_owner boolean NOT NULL DEFAULT false,
    PRIMARY KEY (tenant_id, subject)
);

-- Each branch has one default warehouse in the core scope.
CREATE TABLE branch (
    tenant_id uuid NOT NULL REFERENCES tenant,
    id uuid NOT NULL DEFAULT gen_random_uuid(),
    name text NOT NULL CHECK (btrim(name) <> ''),
    PRIMARY KEY (tenant_id, id)
);

CREATE TABLE branch_access (
    tenant_id uuid NOT NULL,
    branch_id uuid NOT NULL,
    subject uuid NOT NULL,
    can_sell boolean NOT NULL,
    can_manage_stock boolean NOT NULL,
    PRIMARY KEY (tenant_id, branch_id, subject),
    FOREIGN KEY (tenant_id, branch_id) REFERENCES branch,
    FOREIGN KEY (tenant_id, subject) REFERENCES member,
    CHECK (can_sell OR can_manage_stock)
);

CREATE TABLE category (
    tenant_id uuid NOT NULL REFERENCES tenant,
    id uuid NOT NULL DEFAULT gen_random_uuid(),
    name text NOT NULL CHECK (btrim(name) <> ''),
    PRIMARY KEY (tenant_id, id),
    UNIQUE (tenant_id, name)
);

CREATE TABLE product (
    tenant_id uuid NOT NULL REFERENCES tenant,
    id uuid NOT NULL DEFAULT gen_random_uuid(),
    sku text NOT NULL CHECK (sku <> '' AND sku = btrim(sku)),
    name text NOT NULL CHECK (btrim(name) <> ''),
    category_id uuid,
    is_active boolean NOT NULL DEFAULT true,
    default_lead_days integer CHECK (default_lead_days >= 0),
    FOREIGN KEY (tenant_id, category_id) REFERENCES category,
    PRIMARY KEY (tenant_id, id),
    UNIQUE (tenant_id, sku)
);

CREATE TABLE sales_order (
    tenant_id uuid NOT NULL,
    id uuid NOT NULL DEFAULT gen_random_uuid(),
    branch_id uuid NOT NULL,
    channel text NOT NULL CHECK (channel IN ('facebook', 'tiktok', 'zalo', 'website')),
    source text NOT NULL CHECK (source IN ('manual', 'csv')),
    external_ref text CHECK (external_ref <> '' AND external_ref = btrim(external_ref)),
    status text NOT NULL DEFAULT 'draft' CHECK (status IN ('draft', 'confirmed', 'cancelled', 'shipped')),
    created_at timestamptz NOT NULL DEFAULT now(),
    shipped_at timestamptz,
    PRIMARY KEY (tenant_id, id),
    UNIQUE (tenant_id, branch_id, id),
    UNIQUE (tenant_id, channel, external_ref),
    FOREIGN KEY (tenant_id, branch_id) REFERENCES branch,
    CHECK (source <> 'csv' OR external_ref IS NOT NULL),
    CHECK ((status = 'shipped') = (shipped_at IS NOT NULL))
);

CREATE TABLE sales_line (
    tenant_id uuid NOT NULL,
    branch_id uuid NOT NULL,
    order_id uuid NOT NULL,
    product_id uuid NOT NULL,
    quantity integer NOT NULL CHECK (quantity > 0),
    unit_price numeric(16,2) NOT NULL CHECK (unit_price >= 0 AND unit_price <> 'NaN'),
    PRIMARY KEY (tenant_id, branch_id, order_id, product_id),
    FOREIGN KEY (tenant_id, branch_id, order_id) REFERENCES sales_order (tenant_id, branch_id, id),
    FOREIGN KEY (tenant_id, product_id) REFERENCES product
);

CREATE TABLE stock_balance (
    tenant_id uuid NOT NULL,
    branch_id uuid NOT NULL,
    product_id uuid NOT NULL,
    on_hand integer NOT NULL DEFAULT 0,
    reserved integer NOT NULL DEFAULT 0,
    available integer GENERATED ALWAYS AS (on_hand - reserved) STORED,
    PRIMARY KEY (tenant_id, branch_id, product_id),
    FOREIGN KEY (tenant_id, branch_id) REFERENCES branch,
    FOREIGN KEY (tenant_id, product_id) REFERENCES product,
    CHECK (reserved >= 0 AND on_hand >= reserved)
);

CREATE DOMAIN forecast_units AS numeric(14,3)
    CHECK (VALUE >= 0 AND VALUE <> 'NaN');

CREATE TABLE promotion (
    tenant_id uuid NOT NULL,
    branch_id uuid NOT NULL,
    product_id uuid NOT NULL,
    id uuid NOT NULL DEFAULT gen_random_uuid(),
    starts_on date NOT NULL,
    ends_on date NOT NULL CHECK (ends_on >= starts_on),
    PRIMARY KEY (tenant_id, id),
    FOREIGN KEY (tenant_id, branch_id) REFERENCES branch,
    FOREIGN KEY (tenant_id, product_id) REFERENCES product
);

CREATE TABLE forecast (
    tenant_id uuid NOT NULL,
    branch_id uuid NOT NULL,
    product_id uuid NOT NULL,
    as_of date NOT NULL,
    model_version text NOT NULL CHECK (btrim(model_version) <> ''),
    created_at timestamptz NOT NULL DEFAULT clock_timestamp(),
    PRIMARY KEY (tenant_id, branch_id, product_id, as_of, model_version),
    FOREIGN KEY (tenant_id, branch_id) REFERENCES branch,
    FOREIGN KEY (tenant_id, product_id) REFERENCES product
);

CREATE TABLE forecast_day (
    tenant_id uuid NOT NULL,
    branch_id uuid NOT NULL,
    product_id uuid NOT NULL,
    as_of date NOT NULL,
    model_version text NOT NULL,
    forecast_date date NOT NULL CHECK (forecast_date > as_of),
    predicted_units forecast_units NOT NULL,
    p10 forecast_units,
    p90 forecast_units,
    PRIMARY KEY (tenant_id, branch_id, product_id, as_of, model_version, forecast_date),
    FOREIGN KEY (tenant_id, branch_id, product_id, as_of, model_version) REFERENCES forecast,
    CHECK ((p10 IS NULL) = (p90 IS NULL) AND p10 <= p90)
);

-- One decision and one full delivery per SKU in the core scope.
CREATE TABLE replenishment (
    tenant_id uuid NOT NULL,
    branch_id uuid NOT NULL,
    product_id uuid NOT NULL,
    id uuid NOT NULL DEFAULT gen_random_uuid(),
    as_of date NOT NULL,
    model_version text NOT NULL,
    available_snapshot integer NOT NULL CHECK (available_snapshot >= 0),
    inbound_snapshot integer NOT NULL CHECK (inbound_snapshot >= 0),
    lead_days integer NOT NULL CHECK (lead_days >= 0),
    coverage_days integer NOT NULL CHECK (coverage_days >= 1 AND coverage_days >= lead_days),
    forecast_demand numeric NOT NULL CHECK (forecast_demand >= 0),
    safety_stock integer NOT NULL CHECK (safety_stock >= 0),
    order_by date NOT NULL,
    quantity integer GENERATED ALWAYS AS
        (greatest(0, ceil(forecast_demand + safety_stock - available_snapshot - inbound_snapshot))) STORED,
    reason text NOT NULL CHECK (btrim(reason) <> ''),
    created_at timestamptz NOT NULL DEFAULT clock_timestamp(),
    status text NOT NULL DEFAULT 'proposed' CHECK (status IN ('proposed', 'ordered', 'received', 'cancelled')),
    expected_on date,
    approved_by uuid,
    PRIMARY KEY (tenant_id, branch_id, product_id, id),
    FOREIGN KEY (tenant_id, branch_id, product_id, as_of, model_version) REFERENCES forecast,
    FOREIGN KEY (tenant_id, approved_by) REFERENCES member,
    CHECK (quantity > 0),
    CHECK (status NOT IN ('ordered', 'received') OR (approved_by IS NOT NULL AND expected_on IS NOT NULL))
);

-- Each row describes one stock movement. A transfer records both branches in one row.
CREATE TABLE stock_event (
    tenant_id uuid NOT NULL,
    id uuid NOT NULL DEFAULT gen_random_uuid(),
    branch_id uuid NOT NULL,
    product_id uuid NOT NULL,
    kind text NOT NULL CHECK (kind IN ('receipt', 'adjust', 'transfer', 'reserve', 'release', 'ship')),
    quantity integer NOT NULL CHECK (quantity <> 0),
    to_branch_id uuid,
    order_id uuid,
    replenishment_id uuid,
    actor uuid NOT NULL,
    occurred_at timestamptz NOT NULL DEFAULT clock_timestamp(),
    note text,
    PRIMARY KEY (tenant_id, id),
    FOREIGN KEY (tenant_id, branch_id) REFERENCES branch,
    FOREIGN KEY (tenant_id, to_branch_id) REFERENCES branch,
    FOREIGN KEY (tenant_id, product_id) REFERENCES product,
    FOREIGN KEY (tenant_id, actor) REFERENCES member,
    FOREIGN KEY (tenant_id, branch_id, order_id, product_id) REFERENCES sales_line,
    FOREIGN KEY (tenant_id, branch_id, product_id, replenishment_id) REFERENCES replenishment,
    UNIQUE (tenant_id, order_id, product_id, kind),
    UNIQUE (tenant_id, branch_id, product_id, replenishment_id),
    CHECK (kind = 'adjust' OR quantity > 0),
    CHECK (kind <> 'adjust' OR (note IS NOT NULL AND btrim(note) <> '')),
    CHECK ((kind = 'transfer') = (to_branch_id IS NOT NULL) AND branch_id IS DISTINCT FROM to_branch_id),
    CHECK ((kind IN ('reserve', 'release', 'ship')) = (order_id IS NOT NULL)),
    CHECK (replenishment_id IS NULL OR kind = 'receipt')
);

CREATE INDEX stock_event_history ON stock_event (tenant_id, branch_id, product_id, occurred_at);

CREATE TABLE stock_observation (
    tenant_id uuid NOT NULL,
    branch_id uuid NOT NULL,
    product_id uuid NOT NULL,
    event_id uuid NOT NULL,
    sequence_no bigint GENERATED ALWAYS AS IDENTITY,
    observed_at timestamptz NOT NULL,
    available integer NOT NULL CHECK (available >= 0),
    PRIMARY KEY (tenant_id, branch_id, product_id, event_id),
    FOREIGN KEY (tenant_id, branch_id, product_id) REFERENCES stock_balance,
    FOREIGN KEY (tenant_id, event_id) REFERENCES stock_event
);

CREATE INDEX observation_time ON stock_observation
    (tenant_id, branch_id, product_id, observed_at, sequence_no);
CREATE INDEX promotion_dates ON promotion (tenant_id, branch_id, product_id, starts_on, ends_on);
CREATE INDEX order_revenue ON sales_order (tenant_id, branch_id, shipped_at) WHERE status = 'shipped';

-- Transaction-scoped context helpers
CREATE FUNCTION active_tenant() RETURNS uuid
LANGUAGE sql STABLE AS $$ SELECT nullif(current_setting('retail.tenant_id', true), '')::uuid $$;

CREATE FUNCTION active_actor() RETURNS uuid
LANGUAGE sql STABLE AS $$ SELECT nullif(current_setting('retail.subject', true), '')::uuid $$;

CREATE FUNCTION ai_tenant() RETURNS uuid
LANGUAGE sql STABLE AS $$ SELECT nullif(current_setting('retail.ai_tenant', true), '')::uuid $$;

-- Membership tables expose only the current account's own grants.
ALTER TABLE member ENABLE ROW LEVEL SECURITY;
CREATE POLICY own_membership ON member FOR SELECT
    USING (tenant_id = active_tenant() AND subject = active_actor());

ALTER TABLE branch_access ENABLE ROW LEVEL SECURITY;
CREATE POLICY own_assignment ON branch_access FOR SELECT
    USING (tenant_id = active_tenant() AND subject = active_actor());

CREATE FUNCTION is_member(t uuid) RETURNS boolean
LANGUAGE sql STABLE SET search_path = pg_catalog, retail, pg_temp AS $$
    SELECT t = active_tenant() AND EXISTS (
        SELECT 1 FROM member WHERE tenant_id = t AND subject = active_actor()
    )
$$;

CREATE FUNCTION is_owner(t uuid) RETURNS boolean
LANGUAGE sql STABLE SET search_path = pg_catalog, retail, pg_temp AS $$
    SELECT t = active_tenant() AND EXISTS (
        SELECT 1 FROM member WHERE tenant_id = t AND subject = active_actor() AND is_owner
    )
$$;

CREATE FUNCTION branch_allowed(t uuid, b uuid, permission text DEFAULT 'read') RETURNS boolean
LANGUAGE sql STABLE SET search_path = pg_catalog, retail, pg_temp AS $$
    SELECT t = active_tenant() AND (
        EXISTS (SELECT 1 FROM member WHERE tenant_id = t AND subject = active_actor() AND is_owner)
        OR EXISTS (SELECT 1 FROM branch_access WHERE tenant_id = t AND branch_id = b
            AND subject = active_actor() AND (permission = 'read'
                OR (permission = 'sell' AND can_sell) OR (permission = 'stock' AND can_manage_stock)))
    )
$$;

-- Tenant discovery and atomic tenant creation for authenticated users
CREATE FUNCTION my_tenants() RETURNS TABLE(id uuid, name text)
LANGUAGE sql STABLE SECURITY DEFINER SET search_path = pg_catalog, retail, pg_temp AS $$
    SELECT t.id, t.name
    FROM retail.tenant t
    JOIN retail.member m ON m.tenant_id = t.id
    WHERE m.subject = retail.active_actor()
$$;

CREATE FUNCTION create_tenant(tenant_name text) RETURNS TABLE(id uuid, name text)
LANGUAGE plpgsql SECURITY DEFINER SET search_path = pg_catalog, retail, pg_temp AS $$
DECLARE
    actor uuid := retail.active_actor();
    trimmed text := btrim(coalesce(tenant_name, ''));
    new_id uuid;
BEGIN
    IF actor IS NULL THEN
        RAISE EXCEPTION 'Unauthenticated actor.' USING ERRCODE = '42501';
    END IF;
    IF trimmed = '' THEN
        RAISE EXCEPTION 'Tenant name is required.' USING ERRCODE = '23514';
    END IF;

    INSERT INTO retail.tenant (name)
    VALUES (trimmed)
    RETURNING retail.tenant.id INTO new_id;

    INSERT INTO retail.member (tenant_id, subject, is_owner)
    VALUES (new_id, actor, true);

    RETURN QUERY SELECT new_id, trimmed;
END $$;

-- Row-Level Security policies
ALTER TABLE tenant ENABLE ROW LEVEL SECURITY;
CREATE POLICY tenant_read ON tenant FOR SELECT USING (is_member(id));

ALTER TABLE product ENABLE ROW LEVEL SECURITY;
CREATE POLICY product_read ON product FOR SELECT USING (is_member(tenant_id));
CREATE POLICY product_owner_insert ON product FOR INSERT WITH CHECK (is_owner(tenant_id));
CREATE POLICY product_owner_update ON product FOR UPDATE USING (is_owner(tenant_id)) WITH CHECK (is_owner(tenant_id));

ALTER TABLE category ENABLE ROW LEVEL SECURITY;
CREATE POLICY category_read ON category FOR SELECT USING (is_member(tenant_id));
CREATE POLICY category_owner_insert ON category FOR INSERT WITH CHECK (is_owner(tenant_id));
CREATE POLICY category_owner_update ON category FOR UPDATE USING (is_owner(tenant_id)) WITH CHECK (is_owner(tenant_id));

ALTER TABLE branch ENABLE ROW LEVEL SECURITY;
CREATE POLICY branch_read ON branch FOR SELECT USING (branch_allowed(tenant_id, id));
CREATE POLICY branch_owner_insert ON branch FOR INSERT WITH CHECK (is_owner(tenant_id));
CREATE POLICY branch_owner_update ON branch FOR UPDATE USING (is_owner(tenant_id)) WITH CHECK (is_owner(tenant_id));

DO $$
DECLARE relation_name text;
BEGIN
    FOREACH relation_name IN ARRAY ARRAY['sales_order', 'sales_line', 'stock_balance', 'stock_observation',
                                         'promotion', 'forecast', 'forecast_day', 'replenishment']
    LOOP
        EXECUTE format('ALTER TABLE %I ENABLE ROW LEVEL SECURITY', relation_name);
        EXECUTE format('CREATE POLICY branch_read ON %I FOR SELECT USING (branch_allowed(tenant_id, branch_id))', relation_name);
    END LOOP;
END $$;

CREATE POLICY order_create ON sales_order FOR INSERT
    WITH CHECK (branch_allowed(tenant_id, branch_id, 'sell') AND status = 'draft');
CREATE POLICY order_transition ON sales_order FOR UPDATE
    USING (branch_allowed(tenant_id, branch_id))
    WITH CHECK (branch_allowed(tenant_id, branch_id, CASE WHEN status = 'shipped' THEN 'stock' ELSE 'sell' END));
CREATE POLICY lines_create ON sales_line FOR INSERT WITH CHECK (branch_allowed(tenant_id, branch_id, 'sell'));
CREATE POLICY lines_edit ON sales_line FOR UPDATE USING (branch_allowed(tenant_id, branch_id, 'sell'));
CREATE POLICY lines_remove ON sales_line FOR DELETE USING (branch_allowed(tenant_id, branch_id, 'sell'));
CREATE POLICY manage_inbound ON replenishment FOR UPDATE USING (branch_allowed(tenant_id, branch_id, 'stock'));

-- Scoped write policies for the AI background worker
CREATE POLICY ai_forecast_write ON forecast FOR INSERT
    WITH CHECK (tenant_id = ai_tenant());
CREATE POLICY ai_forecast_day_write ON forecast_day FOR INSERT
    WITH CHECK (tenant_id = ai_tenant());
CREATE POLICY ai_replenishment_write ON replenishment FOR INSERT
    WITH CHECK (tenant_id = ai_tenant() AND status = 'proposed');

ALTER TABLE stock_event ENABLE ROW LEVEL SECURITY;
CREATE POLICY event_read ON stock_event FOR SELECT USING (
    branch_allowed(tenant_id, branch_id) OR (to_branch_id IS NOT NULL AND branch_allowed(tenant_id, to_branch_id))
);
CREATE POLICY manual_event ON stock_event FOR INSERT WITH CHECK (
    actor = active_actor() AND branch_allowed(tenant_id, branch_id, 'stock')
    AND kind IN ('receipt', 'adjust', 'transfer') AND replenishment_id IS NULL
    AND (to_branch_id IS NULL OR branch_allowed(tenant_id, to_branch_id, 'stock'))
);

-- Internal trigger functions run with schema owner's rights.
CREATE FUNCTION apply_stock_event() RETURNS trigger
LANGUAGE plpgsql SECURITY DEFINER SET search_path = pg_catalog, retail, pg_temp AS $$
BEGIN
    INSERT INTO stock_balance (tenant_id, branch_id, product_id)
    SELECT NEW.tenant_id, b, NEW.product_id FROM unnest(ARRAY[NEW.branch_id, NEW.to_branch_id]) AS b
    WHERE b IS NOT NULL ORDER BY b
    ON CONFLICT DO NOTHING;

    PERFORM 1 FROM stock_balance
    WHERE tenant_id = NEW.tenant_id AND product_id = NEW.product_id
      AND branch_id IN (NEW.branch_id, NEW.to_branch_id)
    ORDER BY branch_id FOR UPDATE;

    UPDATE stock_balance SET
        on_hand = on_hand + CASE
            WHEN NEW.kind IN ('receipt', 'adjust') THEN NEW.quantity
            WHEN NEW.kind IN ('ship', 'transfer') THEN -NEW.quantity ELSE 0 END,
        reserved = reserved + CASE
            WHEN NEW.kind = 'reserve' THEN NEW.quantity
            WHEN NEW.kind IN ('release', 'ship') THEN -NEW.quantity ELSE 0 END
    WHERE tenant_id = NEW.tenant_id AND branch_id = NEW.branch_id AND product_id = NEW.product_id;

    IF NEW.kind = 'transfer' THEN
        UPDATE stock_balance SET on_hand = on_hand + NEW.quantity
        WHERE tenant_id = NEW.tenant_id AND branch_id = NEW.to_branch_id AND product_id = NEW.product_id;
    END IF;

    INSERT INTO stock_observation (tenant_id, branch_id, product_id, event_id, observed_at, available)
    SELECT tenant_id, branch_id, product_id, NEW.id, clock_timestamp(), available
    FROM stock_balance WHERE tenant_id = NEW.tenant_id AND product_id = NEW.product_id
      AND branch_id IN (NEW.branch_id, NEW.to_branch_id);
    RETURN NULL;
END $$;

CREATE TRIGGER apply_event AFTER INSERT ON stock_event
    FOR EACH ROW EXECUTE FUNCTION apply_stock_event();

CREATE FUNCTION guard_draft_line() RETURNS trigger
LANGUAGE plpgsql SECURITY DEFINER SET search_path = pg_catalog, retail, pg_temp AS $$
DECLARE line sales_line;
BEGIN
    IF TG_OP = 'DELETE' THEN line := OLD; ELSE line := NEW; END IF;
    IF TG_OP = 'UPDATE' AND (OLD.tenant_id, OLD.branch_id, OLD.order_id, OLD.product_id)
        IS DISTINCT FROM (NEW.tenant_id, NEW.branch_id, NEW.order_id, NEW.product_id) THEN
        RAISE EXCEPTION 'Order line keys are immutable';
    END IF;
    PERFORM 1 FROM sales_order WHERE tenant_id = line.tenant_id AND id = line.order_id
        AND branch_id = line.branch_id AND status = 'draft' FOR UPDATE;
    IF NOT FOUND THEN RAISE EXCEPTION 'Editing lines requires a draft order'; END IF;
    RETURN line;
END $$;

CREATE TRIGGER draft_lines BEFORE INSERT OR UPDATE OR DELETE ON sales_line
    FOR EACH ROW EXECUTE FUNCTION guard_draft_line();

CREATE FUNCTION transition_order() RETURNS trigger
LANGUAGE plpgsql SECURITY DEFINER SET search_path = pg_catalog, retail, pg_temp AS $$
DECLARE event_kind text;
BEGIN
    IF TG_OP = 'INSERT' THEN
        IF NEW.status <> 'draft' THEN RAISE EXCEPTION 'New orders must be drafts'; END IF;
        RETURN NEW;
    END IF;
    IF NEW.status = OLD.status THEN RETURN NEW; END IF;
    CASE
        WHEN OLD.status = 'draft' AND NEW.status = 'cancelled' THEN RETURN NEW;
        WHEN OLD.status = 'draft' AND NEW.status = 'confirmed' THEN event_kind := 'reserve';
        WHEN OLD.status = 'confirmed' AND NEW.status = 'cancelled' THEN event_kind := 'release';
        WHEN OLD.status = 'confirmed' AND NEW.status = 'shipped' THEN
            event_kind := 'ship';
            NEW.shipped_at := clock_timestamp();
        ELSE RAISE EXCEPTION 'Invalid order transition from % to %', OLD.status, NEW.status;
    END CASE;

    INSERT INTO stock_event (tenant_id, branch_id, product_id, order_id, kind, quantity, actor)
    SELECT tenant_id, branch_id, product_id, order_id, event_kind, quantity, active_actor()
    FROM sales_line WHERE tenant_id = NEW.tenant_id AND branch_id = NEW.branch_id AND order_id = NEW.id
    ORDER BY product_id;
    IF NOT FOUND THEN RAISE EXCEPTION 'Order requires at least one line'; END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER order_state BEFORE INSERT OR UPDATE OF status ON sales_order
    FOR EACH ROW EXECUTE FUNCTION transition_order();

CREATE FUNCTION transition_replenishment() RETURNS trigger
LANGUAGE plpgsql SECURITY DEFINER SET search_path = pg_catalog, retail, pg_temp AS $$
DECLARE day_count integer;
BEGIN
    IF TG_OP = 'INSERT' THEN
        IF NEW.status <> 'proposed' THEN RAISE EXCEPTION 'New recommendations must be proposed'; END IF;
        SELECT count(*), sum(predicted_units) INTO day_count, NEW.forecast_demand
        FROM forecast_day WHERE tenant_id = NEW.tenant_id AND branch_id = NEW.branch_id
          AND product_id = NEW.product_id AND as_of = NEW.as_of AND model_version = NEW.model_version
          AND forecast_date BETWEEN NEW.as_of + 1 AND NEW.as_of + NEW.coverage_days;
        IF day_count <> NEW.coverage_days THEN
            RAISE EXCEPTION 'Forecast must cover all % days of replenishment', NEW.coverage_days;
        END IF;
        RETURN NEW;
    END IF;
    IF NEW.status = OLD.status THEN RETURN NEW; END IF;
    CASE
        WHEN OLD.status = 'proposed' AND NEW.status = 'ordered' THEN NEW.approved_by := active_actor();
        WHEN OLD.status IN ('proposed', 'ordered') AND NEW.status = 'cancelled' THEN RETURN NEW;
        WHEN OLD.status = 'ordered' AND NEW.status = 'received' THEN
            INSERT INTO stock_event (tenant_id, branch_id, product_id, replenishment_id, kind, quantity, actor)
            VALUES (NEW.tenant_id, NEW.branch_id, NEW.product_id, NEW.id, 'receipt', OLD.quantity, active_actor());
        ELSE RAISE EXCEPTION 'Invalid replenishment transition from % to %', OLD.status, NEW.status;
    END CASE;
    RETURN NEW;
END $$;

CREATE TRIGGER replenishment_state BEFORE INSERT OR UPDATE OF status ON replenishment
    FOR EACH ROW EXECUTE FUNCTION transition_replenishment();

-- Complete business days only. Read underlying rows as the caller to preserve branch RLS.
CREATE VIEW daily_sales_aggregations WITH (security_invoker = true) AS
WITH sales AS (
    SELECT l.tenant_id, l.branch_id, l.product_id,
           (o.shipped_at AT TIME ZONE 'Asia/Ho_Chi_Minh')::date AS record_date,
           sum(l.quantity) AS total_sold_qty,
           sum(l.quantity * l.unit_price) / sum(l.quantity) AS avg_selling_price
    FROM sales_line l JOIN sales_order o
      ON (o.tenant_id, o.branch_id, o.id) = (l.tenant_id, l.branch_id, l.order_id)
    WHERE o.status = 'shipped'
    GROUP BY l.tenant_id, l.branch_id, l.product_id, record_date
), spans AS (
    SELECT tenant_id, branch_id, product_id, available, observed_at,
           lead(observed_at, 1, 'infinity'::timestamptz) OVER (
               PARTITION BY tenant_id, branch_id, product_id ORDER BY observed_at, sequence_no
           ) AS next_at
    FROM stock_observation
), activity AS (
    SELECT tenant_id, branch_id, product_id, record_date FROM sales
    UNION ALL
    SELECT tenant_id, branch_id, product_id, starts_on FROM promotion
    UNION ALL
    SELECT tenant_id, branch_id, product_id, (observed_at AT TIME ZONE 'Asia/Ho_Chi_Minh')::date FROM spans
), start_dates AS (
    SELECT tenant_id, branch_id, product_id, min(record_date) AS first_day FROM activity
    GROUP BY tenant_id, branch_id, product_id
), days AS (
    SELECT tenant_id, branch_id, product_id, first_day + n AS record_date,
           (first_day + n)::timestamp AT TIME ZONE 'Asia/Ho_Chi_Minh' AS day_start,
           (first_day + n + 1)::timestamp AT TIME ZONE 'Asia/Ho_Chi_Minh' AS day_end
    FROM start_dates CROSS JOIN LATERAL generate_series(
        0, (statement_timestamp() AT TIME ZONE 'Asia/Ho_Chi_Minh')::date - first_day - 1
    ) AS n
), availability AS (
    SELECT d.tenant_id, d.branch_id, d.product_id, d.record_date,
           CASE WHEN min(s.observed_at) <= d.day_start THEN
               coalesce(sum(extract(epoch FROM least(s.next_at, d.day_end) - greatest(s.observed_at, d.day_start)))
                        FILTER (WHERE s.available = 0), 0) / 3600
           END AS stockout_hours
    FROM days d LEFT JOIN spans s
      ON (s.tenant_id, s.branch_id, s.product_id) = (d.tenant_id, d.branch_id, d.product_id)
     AND s.observed_at < d.day_end AND s.next_at > d.day_start
    GROUP BY d.tenant_id, d.branch_id, d.product_id, d.record_date, d.day_start
)
SELECT a.tenant_id, a.branch_id, a.product_id, a.record_date,
       coalesce(s.total_sold_qty, 0) AS total_sold_qty, s.avg_selling_price,
       EXISTS (SELECT FROM promotion p
               WHERE (p.tenant_id, p.branch_id, p.product_id) = (a.tenant_id, a.branch_id, a.product_id)
                 AND a.record_date BETWEEN p.starts_on AND p.ends_on) AS is_promo_day,
       a.stockout_hours
FROM availability a LEFT JOIN sales s USING (tenant_id, branch_id, product_id, record_date);

-- Scoped history reader for the AI background worker
CREATE FUNCTION ai_sales_history(p_tenant uuid)
RETURNS SETOF daily_sales_aggregations
LANGUAGE plpgsql STABLE SECURITY DEFINER
SET search_path = pg_catalog, retail, pg_temp AS $$
BEGIN
    IF p_tenant IS NULL OR p_tenant IS DISTINCT FROM ai_tenant() THEN
        RAISE EXCEPTION 'retail.ai_tenant must be pinned to the enterprise being read';
    END IF;
    RETURN QUERY SELECT v.* FROM daily_sales_aggregations v WHERE v.tenant_id = p_tenant;
END $$;

REVOKE ALL ON FUNCTION apply_stock_event(), guard_draft_line(), transition_order(),
    transition_replenishment(), my_tenants(), create_tenant(text), ai_sales_history(uuid) FROM PUBLIC;
COMMIT;
