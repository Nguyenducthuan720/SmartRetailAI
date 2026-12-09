using Dapper;
using SmartRetailAI.BuildingBlocks.Application;
using SmartRetailAI.BuildingBlocks.Domain;
using SmartRetailAI.BuildingBlocks.Infrastructure;
using SmartRetailAI.Modules.Orders.Application;
using SmartRetailAI.Modules.Orders.Domain;

namespace SmartRetailAI.Modules.Orders.Infrastructure;

public sealed class PostgresOrders(RetailDb db) : IOrderQueries, IOrderWriter
{
    private const string Summary = """
        SELECT o.id,o.channel,o.external_ref AS "externalRef",o.status,o.created_at AS "createdAt",
        coalesce(sum(l.quantity * l.unit_price),0) AS total
        FROM retail.sales_order o LEFT JOIN retail.sales_line l
        ON (l.tenant_id,l.branch_id,l.order_id)=(o.tenant_id,o.branch_id,o.id)
        WHERE o.tenant_id=@tenantId AND o.branch_id=@branchId
        """;
    public Task<IEnumerable<OrderSummary>> List(BranchScope scope) =>
        db.Connection.QueryAsync<OrderSummary>(Summary + " GROUP BY o.tenant_id,o.id ORDER BY o.created_at DESC,o.id LIMIT 100", scope);

    public async Task<DispatchQueue> GetDispatchQueue(BranchScope scope, int page)
    {
        if (page < 1) throw new BusinessRuleException("Số trang phải từ 1 trở lên.");
        const int pageSize = 10;
        const string sql = """
            WITH pending AS (
                SELECT id, channel, external_ref, status, created_at
                FROM retail.sales_order
                WHERE tenant_id=@tenantId AND branch_id=@branchId AND status='confirmed'
            ), page AS (
                SELECT * FROM pending ORDER BY created_at,id LIMIT @pageSize OFFSET @offset
            )
            SELECT counts.total, p.id, p.channel, p.external_ref AS "externalRef", p.status,
                   p.created_at AS "createdAt", coalesce(lines.amount,0) AS total
            FROM (SELECT count(*) AS total FROM pending) counts
            LEFT JOIN page p ON true
            LEFT JOIN LATERAL (
                SELECT sum(quantity * unit_price) AS amount FROM retail.sales_line
                WHERE tenant_id=@tenantId AND branch_id=@branchId AND order_id=p.id
            ) lines ON true
            ORDER BY p.created_at,p.id
            """;
        long total = 0;
        var rows = await db.Connection.QueryAsync<long, OrderSummary, OrderSummary?>(sql,
            (count, item) => { total = count; return item; },
            new { scope.TenantId, scope.BranchId, pageSize, offset = (long)(page - 1) * pageSize }, splitOn: "id");
        return new DispatchQueue(total, pageSize, rows.OfType<OrderSummary>());
    }

    public async Task<OrderDetail> Get(BranchScope scope, Guid id)
    {
        var keys = new { scope.TenantId, scope.BranchId, id };
        var order = await db.Connection.QuerySingleOrDefaultAsync<OrderSummary>(Summary + " AND o.id=@id GROUP BY o.tenant_id,o.id", keys)
            ?? throw new ApplicationFailure(Failure.NotFound, "Không tìm thấy đơn.");
        var lines = await db.Connection.QueryAsync<LineSummary>("""
        SELECT p.sku,p.name,l.quantity,l.unit_price AS "unitPrice" FROM retail.sales_line l
        JOIN retail.product p ON (p.tenant_id,p.id)=(l.tenant_id,l.product_id)
        WHERE l.tenant_id=@tenantId AND l.branch_id=@branchId AND l.order_id=@id ORDER BY p.sku
        """, keys);
        return new OrderDetail(order, lines);
    }

    public async Task<bool> InsertHeader(BranchScope scope, OrderDraft draft, string source)
    {
        var reference = string.IsNullOrWhiteSpace(draft.ExternalRef) ? null : draft.ExternalRef.Trim();
        return await db.Connection.ExecuteAsync("""
        INSERT INTO retail.sales_order(tenant_id,id,branch_id,channel,source,external_ref)
        VALUES (@tenantId,@id,@branchId,@channel,@source,@reference)
        ON CONFLICT (tenant_id,channel,external_ref) DO NOTHING
        """,
            new { scope.TenantId, scope.BranchId, draft.Id, draft.Channel, source, reference }) == 1;
    }

    public async Task InsertLines(BranchScope scope, Guid id, SaleLine[] lines)
    {
        foreach (var line in lines)
        {
            var count = await db.Connection.ExecuteAsync("""
        INSERT INTO retail.sales_line(tenant_id,branch_id,order_id,product_id,quantity,unit_price)
        SELECT @tenantId,@branchId,@id,id,@quantity,@unitPrice FROM retail.product
        WHERE tenant_id=@tenantId AND id=@productId AND is_active
        """,
                new { scope.TenantId, scope.BranchId, id, line.ProductId, line.Quantity, line.UnitPrice });
            if (count == 0) throw new BusinessRuleException("Một sản phẩm không tồn tại hoặc đã ngừng kinh doanh.");
        }
    }

    public async Task ChangeStatus(BranchScope scope, Guid id, string status)
    {
        var count = await db.Connection.ExecuteAsync("""
        UPDATE retail.sales_order SET status=@status WHERE tenant_id=@tenantId AND branch_id=@branchId AND id=@id
        """, new { scope.TenantId, scope.BranchId, id, status });
        if (count == 0) throw new ApplicationFailure(Failure.NotFound, "Không tìm thấy đơn.");
    }

    private record SkuId(string Sku, Guid Id);
    public async Task<IReadOnlyDictionary<string, Guid>> ProductIds(Guid tenantId) =>
        (await db.Connection.QueryAsync<SkuId>("SELECT sku,id FROM retail.product WHERE tenant_id=@tenantId", new { tenantId }))
            .ToDictionary(p => p.Sku, p => p.Id);
}
