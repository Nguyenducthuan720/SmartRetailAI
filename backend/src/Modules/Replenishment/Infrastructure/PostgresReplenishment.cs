using Dapper;
using SmartRetailAI.BuildingBlocks.Application;
using SmartRetailAI.BuildingBlocks.Domain;
using SmartRetailAI.BuildingBlocks.Infrastructure;
using SmartRetailAI.Modules.Replenishment.Application;

namespace SmartRetailAI.Modules.Replenishment.Infrastructure;

public sealed class PostgresReplenishment(RetailDb db) : IReplenishmentQueries, IReplenishmentWriter
{
    private const string SelectColumns = """
        SELECT r.id,
               r.branch_id AS "branchId",
               r.product_id AS "productId",
               p.sku,
               p.name AS "productName",
               r.as_of AS "asOf",
               r.model_version AS "modelVersion",
               r.available_snapshot AS "availableSnapshot",
               r.inbound_snapshot AS "inboundSnapshot",
               r.lead_days AS "leadDays",
               r.coverage_days AS "coverageDays",
               r.forecast_demand AS "forecastDemand",
               r.safety_stock AS "safetyStock",
               r.order_by AS "orderBy",
               r.quantity,
               r.reason,
               r.status,
               r.expected_on AS "expectedOn",
               r.approved_by AS "approvedBy",
               r.created_at AS "createdAt"
        FROM retail.replenishment r
        JOIN retail.product p ON (p.tenant_id, p.id) = (r.tenant_id, r.product_id)
        WHERE r.tenant_id = @tenantId AND r.branch_id = @branchId
        """;

    public Task<IEnumerable<ReplenishmentSummary>> List(BranchScope scope, string? status = null, Guid? productId = null)
    {
        if (status is not null && status is not ("proposed" or "ordered" or "received" or "cancelled"))
            throw new BusinessRuleException("Trạng thái đề xuất chỉ chấp nhận: proposed, ordered, received hoặc cancelled.");

        return db.Connection.QueryAsync<ReplenishmentSummary>(
            SelectColumns + """
              AND (@status::text IS NULL OR r.status = @status)
              AND (@productId::uuid IS NULL OR r.product_id = @productId)
            ORDER BY r.created_at DESC, r.id
            LIMIT 200
            """,
            new { scope.TenantId, scope.BranchId, status, productId });
    }

    public async Task<ReplenishmentSummary> Get(BranchScope scope, Guid id) =>
        await db.Connection.QuerySingleOrDefaultAsync<ReplenishmentSummary>(
            SelectColumns + " AND r.id = @id",
            new { scope.TenantId, scope.BranchId, id })
        ?? throw new ApplicationFailure(Failure.NotFound, "Không tìm thấy đề xuất nhập hàng.");

    public async Task<IReadOnlyList<StockSnapshotInput>> ReadSnapshots(BranchScope scope)
    {
        var rows = await db.Connection.QueryAsync<StockSnapshotInput>("""
            SELECT p.tenant_id AS "tenantId",
                   @branchId::uuid AS "branchId",
                   p.id AS "productId",
                   coalesce(s.available, 0) AS "available",
                   coalesce((
                       SELECT sum(r.quantity)::int
                       FROM retail.replenishment r
                       WHERE r.tenant_id = p.tenant_id
                         AND r.branch_id = @branchId
                         AND r.product_id = p.id
                         AND r.status = 'ordered'
                   ), 0) AS "inbound",
                   p.default_lead_days AS "leadDays"
            FROM retail.product p
            LEFT JOIN retail.stock_balance s
              ON s.tenant_id = p.tenant_id AND s.branch_id = @branchId AND s.product_id = p.id
            WHERE p.tenant_id = @tenantId AND p.is_active
            ORDER BY p.sku, p.id
            """, scope);
        return rows.ToArray();
    }

    public async Task<ReplenishmentSummary> Approve(BranchScope scope, Guid id, DateOnly expectedOn)
    {
        var count = await db.Connection.ExecuteAsync("""
            UPDATE retail.replenishment
            SET status = 'ordered', expected_on = @expectedOn::date
            WHERE tenant_id = @tenantId AND branch_id = @branchId AND id = @id
            """, new { scope.TenantId, scope.BranchId, id, expectedOn = expectedOn.ToDateTime(TimeOnly.MinValue) });
        if (count == 0)
            throw new ApplicationFailure(Failure.NotFound, "Không tìm thấy đề xuất nhập hàng.");
        return await Get(scope, id);
    }

    public async Task<ReplenishmentSummary> Receive(BranchScope scope, Guid id)
    {
        var count = await db.Connection.ExecuteAsync("""
            UPDATE retail.replenishment
            SET status = 'received'
            WHERE tenant_id = @tenantId AND branch_id = @branchId AND id = @id
            """, new { scope.TenantId, scope.BranchId, id });
        if (count == 0)
            throw new ApplicationFailure(Failure.NotFound, "Không tìm thấy đề xuất nhập hàng.");
        return await Get(scope, id);
    }

    public async Task<ReplenishmentSummary> Cancel(BranchScope scope, Guid id)
    {
        var count = await db.Connection.ExecuteAsync("""
            UPDATE retail.replenishment
            SET status = 'cancelled'
            WHERE tenant_id = @tenantId AND branch_id = @branchId AND id = @id
            """, new { scope.TenantId, scope.BranchId, id });
        if (count == 0)
            throw new ApplicationFailure(Failure.NotFound, "Không tìm thấy đề xuất nhập hàng.");
        return await Get(scope, id);
    }
}
