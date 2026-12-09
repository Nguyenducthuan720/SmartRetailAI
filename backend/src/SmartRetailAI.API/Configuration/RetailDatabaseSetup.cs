using Dapper;
using Npgsql;

namespace SmartRetailAI.API.Configuration;

internal static class RetailDatabaseSetup
{
    public static Task UpgradeTenantFunctions(NpgsqlConnection connection) =>
        connection.ExecuteAsync("""
            DO $migration$
            BEGIN
                IF to_regprocedure('retail.my_tenants()') IS NULL THEN
                    CREATE FUNCTION retail.my_tenants() RETURNS TABLE(id uuid, name text)
                    LANGUAGE sql STABLE SECURITY DEFINER SET search_path = pg_catalog, retail, pg_temp AS $fn$
                        SELECT t.id, t.name
                        FROM retail.tenant t JOIN retail.member m ON m.tenant_id = t.id
                        WHERE m.subject = retail.active_actor()
                    $fn$;
                END IF;

                IF to_regprocedure('retail.create_tenant(text)') IS NULL THEN
                    CREATE FUNCTION retail.create_tenant(tenant_name text) RETURNS TABLE(id uuid, name text)
                    LANGUAGE plpgsql SECURITY DEFINER SET search_path = pg_catalog, retail, pg_temp AS $fn$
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
                        INSERT INTO retail.tenant (name) VALUES (trimmed) RETURNING retail.tenant.id INTO new_id;
                        INSERT INTO retail.member (tenant_id, subject, is_owner) VALUES (new_id, actor, true);
                        RETURN QUERY SELECT new_id, trimmed;
                    END $fn$;
                END IF;
            END $migration$;
            REVOKE ALL ON FUNCTION retail.my_tenants(), retail.create_tenant(text) FROM PUBLIC;
            """);

    public static Task GrantApplicationAccess(NpgsqlConnection connection, string quotedRole) =>
        connection.ExecuteAsync($"""
            GRANT USAGE ON SCHEMA retail TO {quotedRole};
            GRANT SELECT ON ALL TABLES IN SCHEMA retail TO {quotedRole};

            GRANT EXECUTE ON FUNCTION retail.my_tenants() TO {quotedRole};
            GRANT EXECUTE ON FUNCTION retail.create_tenant(text) TO {quotedRole};

            CREATE OR REPLACE FUNCTION retail.team_roster()
            RETURNS TABLE(subject uuid, email text, is_owner boolean, branch_id uuid, can_sell boolean, can_stock boolean)
            LANGUAGE sql STABLE SECURITY DEFINER SET search_path = pg_catalog, retail, pg_temp AS $roster$
                SELECT m.subject, u."Email"::text, m.is_owner, a.branch_id,
                       coalesce(a.can_sell, false), coalesce(a.can_manage_stock, false)
                FROM retail.member m JOIN retail_identity."AspNetUsers" u ON u."Id" = m.subject
                LEFT JOIN retail.branch_access a ON (a.tenant_id,a.subject) = (m.tenant_id,m.subject)
                WHERE m.tenant_id = retail.active_tenant() AND retail.is_owner(m.tenant_id)
            $roster$;

            CREATE OR REPLACE FUNCTION retail.set_staff_access(login text, branch uuid, sell boolean, stock boolean)
            RETURNS text LANGUAGE plpgsql SECURITY DEFINER SET search_path = pg_catalog, retail, pg_temp AS $access$
            DECLARE
                org uuid := retail.active_tenant();
                person uuid;
            BEGIN
                IF retail.is_owner(org) IS NOT TRUE THEN
                    RAISE EXCEPTION 'Owner required' USING ERRCODE='42501';
                END IF;
                IF NOT EXISTS (SELECT FROM retail.branch b WHERE b.tenant_id=org AND b.id=branch) THEN RETURN 'branch'; END IF;
                SELECT u."Id" INTO person FROM retail_identity."AspNetUsers" u WHERE u."NormalizedUserName"=login;
                IF person IS NULL THEN RETURN 'account'; END IF;
                PERFORM pg_advisory_xact_lock(hashtextextended(org::text || person::text, 0));
                IF EXISTS (SELECT FROM retail.member m WHERE m.tenant_id=org AND m.subject=person AND m.is_owner) THEN
                    RETURN 'owner';
                END IF;
                IF sell OR stock THEN
                    INSERT INTO retail.member(tenant_id,subject) VALUES(org,person) ON CONFLICT DO NOTHING;
                    INSERT INTO retail.branch_access(tenant_id,branch_id,subject,can_sell,can_manage_stock)
                        VALUES(org,branch,person,sell,stock)
                        ON CONFLICT (tenant_id,branch_id,subject) DO UPDATE
                        SET can_sell=excluded.can_sell, can_manage_stock=excluded.can_manage_stock;
                ELSE
                    DELETE FROM retail.branch_access a WHERE a.tenant_id=org AND a.subject=person AND a.branch_id=branch;
                END IF;
                RETURN 'ok';
            END $access$;
            REVOKE ALL ON FUNCTION retail.team_roster(), retail.set_staff_access(text,uuid,boolean,boolean) FROM PUBLIC;
            GRANT EXECUTE ON FUNCTION retail.team_roster(), retail.set_staff_access(text,uuid,boolean,boolean) TO {quotedRole};

            GRANT INSERT (tenant_id, id, name), UPDATE (name) ON retail.branch TO {quotedRole};
            GRANT INSERT (tenant_id, id, name), UPDATE (name) ON retail.category TO {quotedRole};
            GRANT INSERT (tenant_id, id, sku, name, category_id, is_active, default_lead_days),
                  UPDATE (sku, name, category_id, is_active, default_lead_days)
                ON retail.product TO {quotedRole};

            GRANT INSERT (tenant_id, id, branch_id, channel, source, external_ref), UPDATE (status)
                ON retail.sales_order TO {quotedRole};
            GRANT INSERT (tenant_id, branch_id, order_id, product_id, quantity, unit_price),
                  UPDATE (quantity, unit_price), DELETE
                ON retail.sales_line TO {quotedRole};
            GRANT INSERT (tenant_id, id, branch_id, product_id, kind, quantity, to_branch_id, actor, note)
                ON retail.stock_event TO {quotedRole};
            GRANT UPDATE (status, expected_on) ON retail.replenishment TO {quotedRole};
            """);

    public static async Task GrantAiAccess(NpgsqlDataSource data, string role)
    {
        await using var connection = await data.OpenConnectionAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        await connection.ExecuteAsync("SELECT pg_advisory_xact_lock(71253301)");
        var quotedRole = new NpgsqlCommandBuilder().QuoteIdentifier(role);
        await connection.ExecuteAsync($"""
            GRANT USAGE ON SCHEMA retail TO {quotedRole};
            GRANT SELECT ON retail.forecast, retail.forecast_day, retail.replenishment TO {quotedRole};
            GRANT INSERT (tenant_id, branch_id, product_id, as_of, model_version)
                ON retail.forecast TO {quotedRole};
            GRANT INSERT (tenant_id, branch_id, product_id, as_of, model_version,
                          forecast_date, predicted_units, p10, p90)
                ON retail.forecast_day TO {quotedRole};
            GRANT INSERT (tenant_id, branch_id, product_id, as_of, model_version,
                          available_snapshot, inbound_snapshot, lead_days, coverage_days,
                          safety_stock, order_by, reason)
                ON retail.replenishment TO {quotedRole};
            GRANT EXECUTE ON FUNCTION retail.ai_sales_history(uuid) TO {quotedRole};
            CREATE OR REPLACE FUNCTION retail.ai_branch_sales_history(p_tenant uuid, p_branch uuid)
            RETURNS TABLE(tenant_id uuid, branch_id uuid, product_id uuid, sku text, record_date date,
                          total_sold_qty bigint, is_promo_day boolean)
            LANGUAGE sql STABLE SECURITY DEFINER SET search_path = pg_catalog, retail, pg_temp AS $history$
                SELECT h.tenant_id, h.branch_id, h.product_id, p.sku, h.record_date,
                       h.total_sold_qty, h.is_promo_day
                FROM retail.daily_sales_aggregations h
                JOIN retail.product p ON (p.tenant_id, p.id) = (h.tenant_id, h.product_id)
                WHERE h.tenant_id = p_tenant AND p_tenant = retail.ai_tenant()
                  AND h.branch_id = p_branch AND p.is_active
            $history$;
            REVOKE ALL ON FUNCTION retail.ai_branch_sales_history(uuid, uuid) FROM PUBLIC;
            GRANT EXECUTE ON FUNCTION retail.ai_branch_sales_history(uuid, uuid) TO {quotedRole};
            GRANT UPDATE (predicted_units, p10, p90) ON retail.forecast_day TO {quotedRole};

            -- ON CONFLICT and RETURNING require visibility of the rows written by this role.
            -- The worker has no end-user session or IAM table privileges.
            ALTER POLICY branch_read ON retail.forecast USING
                (CASE WHEN retail.active_actor() IS NOT NULL THEN retail.branch_allowed(tenant_id, branch_id) ELSE false END);
            ALTER POLICY branch_read ON retail.forecast_day USING
                (CASE WHEN retail.active_actor() IS NOT NULL THEN retail.branch_allowed(tenant_id, branch_id) ELSE false END);
            ALTER POLICY branch_read ON retail.replenishment USING
                (CASE WHEN retail.active_actor() IS NOT NULL THEN retail.branch_allowed(tenant_id, branch_id) ELSE false END);
            DROP POLICY IF EXISTS ai_result_read ON retail.forecast;
            CREATE POLICY ai_result_read ON retail.forecast FOR SELECT TO {quotedRole}
                USING (tenant_id = retail.ai_tenant());
            DROP POLICY IF EXISTS ai_result_read ON retail.forecast_day;
            CREATE POLICY ai_result_read ON retail.forecast_day FOR SELECT TO {quotedRole}
                USING (tenant_id = retail.ai_tenant());
            DROP POLICY IF EXISTS ai_result_read ON retail.replenishment;
            CREATE POLICY ai_result_read ON retail.replenishment FOR SELECT TO {quotedRole}
                USING (tenant_id = retail.ai_tenant());
            DROP POLICY IF EXISTS ai_day_refresh ON retail.forecast_day;
            CREATE POLICY ai_day_refresh ON retail.forecast_day FOR UPDATE TO {quotedRole}
                USING (tenant_id = retail.ai_tenant()) WITH CHECK (tenant_id = retail.ai_tenant());

            REVOKE INSERT, UPDATE, DELETE ON retail.stock_balance, retail.stock_event,
                retail.stock_observation, retail.sales_order, retail.sales_line,
                retail.member, retail.branch_access FROM {quotedRole};
            """);
        await transaction.CommitAsync();
    }
}
