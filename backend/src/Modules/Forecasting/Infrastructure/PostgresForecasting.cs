using Dapper;
using SmartRetailAI.BuildingBlocks.Application;
using SmartRetailAI.BuildingBlocks.Infrastructure;
using SmartRetailAI.Modules.Forecasting.Application;

namespace SmartRetailAI.Modules.Forecasting.Infrastructure;

public sealed class PostgresForecasting(RetailDb db) : IForecastQueries
{
    public Task<IEnumerable<ForecastSummary>> List(BranchScope scope, Guid? productId = null) =>
        db.Connection.QueryAsync<ForecastSummary>("""
            SELECT f.branch_id AS "branchId",
                   f.product_id AS "productId",
                   p.sku,
                   p.name AS "productName",
                   f.as_of AS "asOf",
                   f.model_version AS "modelVersion",
                   f.created_at AS "createdAt",
                   count(d.forecast_date)::int AS "horizonDays",
                   coalesce(sum(d.predicted_units), 0) AS "totalPredictedUnits"
            FROM retail.forecast f
            JOIN retail.product p ON (p.tenant_id, p.id) = (f.tenant_id, f.product_id)
            LEFT JOIN retail.forecast_day d
              ON (d.tenant_id, d.branch_id, d.product_id, d.as_of, d.model_version)
               = (f.tenant_id, f.branch_id, f.product_id, f.as_of, f.model_version)
            WHERE f.tenant_id = @tenantId
              AND f.branch_id = @branchId
              AND (@productId::uuid IS NULL OR f.product_id = @productId)
            GROUP BY f.tenant_id, f.branch_id, f.product_id, p.sku, p.name, f.as_of, f.model_version, f.created_at
            ORDER BY f.as_of DESC, p.sku, f.model_version
            LIMIT 200
            """, new { scope.TenantId, scope.BranchId, productId });

    public async Task<ForecastDetail> Get(BranchScope scope, Guid productId, DateOnly asOf, string modelVersion)
    {
        var keys = new
        {
            scope.TenantId,
            scope.BranchId,
            productId,
            asOf = asOf.ToDateTime(TimeOnly.MinValue),
            modelVersion
        };

        var header = await db.Connection.QuerySingleOrDefaultAsync<ForecastSummary>("""
            SELECT f.branch_id AS "branchId",
                   f.product_id AS "productId",
                   p.sku,
                   p.name AS "productName",
                   f.as_of AS "asOf",
                   f.model_version AS "modelVersion",
                   f.created_at AS "createdAt",
                   count(d.forecast_date)::int AS "horizonDays",
                   coalesce(sum(d.predicted_units), 0) AS "totalPredictedUnits"
            FROM retail.forecast f
            JOIN retail.product p ON (p.tenant_id, p.id) = (f.tenant_id, f.product_id)
            LEFT JOIN retail.forecast_day d
              ON (d.tenant_id, d.branch_id, d.product_id, d.as_of, d.model_version)
               = (f.tenant_id, f.branch_id, f.product_id, f.as_of, f.model_version)
            WHERE f.tenant_id = @tenantId
              AND f.branch_id = @branchId
              AND f.product_id = @productId
              AND f.as_of = @asOf::date
              AND f.model_version = @modelVersion
            GROUP BY f.tenant_id, f.branch_id, f.product_id, p.sku, p.name, f.as_of, f.model_version, f.created_at
            """, keys)
            ?? throw new ApplicationFailure(Failure.NotFound, "Không tìm thấy kết quả dự báo.");

        var days = await db.Connection.QueryAsync<ForecastDayItem>("""
            SELECT forecast_date AS "forecastDate",
                   predicted_units AS "predictedUnits",
                   p10,
                   p90
            FROM retail.forecast_day
            WHERE tenant_id = @tenantId
              AND branch_id = @branchId
              AND product_id = @productId
              AND as_of = @asOf::date
              AND model_version = @modelVersion
            ORDER BY forecast_date
            """, keys);

        return new ForecastDetail(header, days);
    }
}
