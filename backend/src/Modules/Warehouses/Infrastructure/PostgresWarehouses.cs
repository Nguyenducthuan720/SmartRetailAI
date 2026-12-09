using Dapper;
using SmartRetailAI.BuildingBlocks.Application;
using SmartRetailAI.BuildingBlocks.Domain;
using SmartRetailAI.BuildingBlocks.Infrastructure;
using SmartRetailAI.Modules.Warehouses.Application;

namespace SmartRetailAI.Modules.Warehouses.Infrastructure;

public sealed class PostgresWarehouses(RetailDb db) : IBranchQueries, IBranchWriter
{
    public Task<IEnumerable<BranchSummary>> List() => db.Connection.QueryAsync<BranchSummary>("""
        SELECT id, name,
               retail.branch_allowed(tenant_id, id, 'sell') AS "canSell",
               retail.branch_allowed(tenant_id, id, 'stock') AS "canStock"
        FROM retail.branch
        ORDER BY name, id
        """);

    public async Task<BranchSummary> Create(Guid tenantId, string name)
    {
        var trimmed = name?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(trimmed))
            throw new BusinessRuleException("Tên chi nhánh không được để trống.");

        var id = Guid.NewGuid();
        return await db.Connection.QuerySingleAsync<BranchSummary>("""
            INSERT INTO retail.branch (tenant_id, id, name)
            VALUES (@tenantId, @id, @trimmed)
            RETURNING id, name,
                      retail.branch_allowed(tenant_id, id, 'sell') AS "canSell",
                      retail.branch_allowed(tenant_id, id, 'stock') AS "canStock"
            """, new { tenantId, id, trimmed });
    }

    public async Task<BranchSummary> Update(Guid tenantId, Guid id, string name)
    {
        var trimmed = name?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(trimmed))
            throw new BusinessRuleException("Tên chi nhánh không được để trống.");

        return await db.Connection.QuerySingleOrDefaultAsync<BranchSummary>("""
            UPDATE retail.branch
            SET name = @trimmed
            WHERE tenant_id = @tenantId AND id = @id
            RETURNING id, name,
                      retail.branch_allowed(tenant_id, id, 'sell') AS "canSell",
                      retail.branch_allowed(tenant_id, id, 'stock') AS "canStock"
            """, new { tenantId, id, trimmed })
            ?? throw new ApplicationFailure(Failure.NotFound, "Không tìm thấy chi nhánh hoặc bạn không có quyền cập nhật.");
    }
}
