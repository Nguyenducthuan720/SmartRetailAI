using Dapper;
using SmartRetailAI.BuildingBlocks.Application;
using SmartRetailAI.BuildingBlocks.Domain;
using SmartRetailAI.BuildingBlocks.Infrastructure;
using SmartRetailAI.Modules.Reporting.Application;

namespace SmartRetailAI.Modules.Reporting.Infrastructure;

public sealed class PostgresReporting(RetailDb db) : IRevenueQueries
{
    public Task<IEnumerable<RevenueRow>> Get(BranchScope scope, DateOnly from, DateOnly to) => db.Connection.QueryAsync<RevenueRow>("""
        SELECT to_char(o.shipped_at AT TIME ZONE 'Asia/Ho_Chi_Minh','YYYY-MM-DD') AS day, o.channel,
        count(DISTINCT o.id) AS orders, sum(l.quantity*l.unit_price) AS total
        FROM retail.sales_order o JOIN retail.sales_line l
        ON (l.tenant_id,l.branch_id,l.order_id)=(o.tenant_id,o.branch_id,o.id)
        WHERE o.tenant_id=@tenantId AND o.branch_id=@branchId AND o.status='shipped'
        AND o.shipped_at >= @start::date::timestamp AT TIME ZONE 'Asia/Ho_Chi_Minh'
        AND o.shipped_at < (@endDate::date+1)::timestamp AT TIME ZONE 'Asia/Ho_Chi_Minh'
        GROUP BY day,o.channel ORDER BY day DESC,o.channel
        """,
        new { scope.TenantId, scope.BranchId, start = from.ToDateTime(TimeOnly.MinValue), endDate = to.ToDateTime(TimeOnly.MinValue) });
}
