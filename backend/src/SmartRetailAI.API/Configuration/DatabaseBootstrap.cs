using Dapper;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using SmartRetailAI.Modules.Identity.Infrastructure;

namespace SmartRetailAI.API.Configuration;

internal static class DatabaseBootstrap
{
    public static async Task Run(IServiceProvider services, IConfiguration config)
    {
        using var scope = services.CreateScope();
        var identity = scope.ServiceProvider.GetRequiredService<AccountDb>();
        const string role = "smartretail_app";
        const string aiRole = "retail_ai";

        await identity.Database.OpenConnectionAsync();
        await using var tx = await identity.Database.BeginTransactionAsync();
        var c = (NpgsqlConnection)identity.Database.GetDbConnection();
        await c.ExecuteAsync("SELECT pg_advisory_xact_lock(71253301)");

        await EnsureRole(c, role, config["Database:AppPassword"]);
        await EnsureRole(c, aiRole, config["Database:AiPassword"]);

        if (!await c.ExecuteScalarAsync<bool>("""SELECT to_regclass('retail.tenant') IS NOT NULL"""))
        {
            await c.ExecuteAsync(await ReadSql("001-schema.sql"));
        }

        if (!await c.ExecuteScalarAsync<bool>("""
            SELECT EXISTS(SELECT FROM pg_roles r WHERE rolname=@role AND rolcanlogin AND NOT rolsuper
              AND NOT rolbypassrls AND NOT pg_has_role(r.oid, (SELECT relowner FROM pg_class WHERE oid='retail.sales_order'::regclass), 'USAGE'))
            """, new { role }))
            throw new InvalidOperationException("Cần tạo một Login Role PostgreSQL riêng cho API.");

        if (!await c.ExecuteScalarAsync<bool>("""SELECT to_regclass('retail_identity."AspNetUsers"') IS NOT NULL"""))
            await c.ExecuteAsync(identity.Database.GenerateCreateScript());

        var quoted = new NpgsqlCommandBuilder().QuoteIdentifier(role);

        await c.ExecuteAsync($"""
            CREATE TABLE IF NOT EXISTS retail_identity.refresh_session (
                id uuid PRIMARY KEY,
                user_id uuid NOT NULL REFERENCES retail_identity."AspNetUsers" ("Id") ON DELETE CASCADE,
                token_hash bytea NOT NULL UNIQUE,
                security_stamp text NOT NULL,
                expires_at timestamptz NOT NULL
            );
            CREATE INDEX IF NOT EXISTS refresh_session_user_expiry
                ON retail_identity.refresh_session (user_id, expires_at);

            GRANT USAGE ON SCHEMA retail_identity TO {quoted};
            GRANT SELECT ON ALL TABLES IN SCHEMA retail_identity TO {quoted};
            GRANT INSERT, UPDATE ON retail_identity."AspNetUsers" TO {quoted};
            GRANT SELECT, INSERT, DELETE, UPDATE (token_hash)
                ON retail_identity.refresh_session TO {quoted};
            """);

        await RetailDatabaseSetup.UpgradeTenantFunctions(c);
        await RetailDatabaseSetup.GrantApplicationAccess(c, quoted);

        await tx.CommitAsync();
        await RetailDatabaseSetup.GrantAiAccess(scope.ServiceProvider.GetRequiredService<NpgsqlDataSource>(), aiRole);
    }

    private static async Task EnsureRole(NpgsqlConnection connection, string role, string? password)
    {
        if (string.IsNullOrWhiteSpace(password))
            throw new InvalidOperationException($"Thiếu mật khẩu cấu hình cho {role}.");
        var exists = await connection.ExecuteScalarAsync<bool>(
            "SELECT EXISTS(SELECT FROM pg_roles WHERE rolname=@role)", new { role });
        if (!exists)
        {
            var sql = await connection.ExecuteScalarAsync<string>(
                "SELECT format('CREATE ROLE %I LOGIN PASSWORD %L', @role::text, @password::text)", new { role, password });
            await connection.ExecuteAsync(sql!);
        }
        else if (!await connection.ExecuteScalarAsync<bool>("""
            SELECT rolcanlogin AND NOT rolsuper AND NOT rolbypassrls AND NOT rolcreaterole
                   AND NOT rolcreatedb AND NOT pg_has_role(oid, current_user, 'MEMBER')
            FROM pg_roles WHERE rolname=@role
            """, new { role }))
            throw new InvalidOperationException($"Role {role} cần là tài khoản ứng dụng có giới hạn quyền.");
    }

    private static async Task<string> ReadSql(string fileName)
    {
        var raw = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "sql", fileName));
        return string.Join('\n', raw.Split('\n').Where(line => line.Trim() is not ("BEGIN;" or "COMMIT;")));
    }
}
