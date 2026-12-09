using Dapper;
using SmartRetailAI.BuildingBlocks.Application;
using SmartRetailAI.BuildingBlocks.Domain;
using SmartRetailAI.BuildingBlocks.Infrastructure;
using SmartRetailAI.Modules.Inventory.Application;
using SmartRetailAI.Modules.Inventory.Domain;

namespace SmartRetailAI.Modules.Inventory.Infrastructure;

public sealed class PostgresInventory(RetailDb db) : IStockQueries, IStockWriter
{
    public Task<IEnumerable<StockItem>> List(BranchScope scope) => db.Connection.QueryAsync<StockItem>("""
        SELECT p.id,p.sku,p.name,p.is_active AS active, coalesce(s.on_hand,0) AS "onHand",
        coalesce(s.reserved,0) AS reserved,coalesce(s.available,0) AS available
        FROM retail.product p LEFT JOIN retail.stock_balance s
        ON s.tenant_id=p.tenant_id AND s.product_id=p.id AND s.branch_id=@branchId
        WHERE p.tenant_id=@tenantId ORDER BY p.sku
        """, scope);
    public Task<IEnumerable<StockEventSummary>> ListEvents(BranchScope scope, Guid? productId = null) => db.Connection.QueryAsync<StockEventSummary>("""
        SELECT e.id, e.product_id AS "productId", p.sku, p.name AS "productName",
               e.kind, e.quantity, e.to_branch_id AS "toBranchId", e.order_id AS "orderId",
               e.occurred_at AS "occurredAt", e.note
        FROM retail.stock_event e
        JOIN retail.product p ON (p.tenant_id, p.id) = (e.tenant_id, e.product_id)
        WHERE e.tenant_id = @tenantId AND (e.branch_id = @branchId OR e.to_branch_id = @branchId)
          AND (@productId::uuid IS NULL OR e.product_id = @productId)
        ORDER BY e.occurred_at DESC, e.id
        LIMIT 200
        """, new { scope.TenantId, scope.BranchId, productId });

    public Task Insert(BranchScope scope, StockMovement m) => db.Connection.ExecuteAsync("""
        INSERT INTO retail.stock_event(tenant_id,id,branch_id,product_id,kind,quantity,to_branch_id,actor,note)
        VALUES (@tenantId,@id,@branchId,@productId,@kind,@quantity,@toBranchId,retail.active_actor(),@note)
        """,
        new { scope.TenantId, scope.BranchId, m.Id, m.ProductId, m.Kind, m.Quantity, m.ToBranchId, m.Note });
}
