using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using SmartRetailAI.BuildingBlocks.Application;
using SmartRetailAI.BuildingBlocks.Domain;
using SmartRetailAI.Modules.Inventory.Application;
using SmartRetailAI.Modules.Reporting.Application;

namespace SmartRetailAI.API.Controllers;

/// <summary>
/// Báo cáo bán hàng và tổng hợp tồn kho theo chi nhánh.
/// </summary>
[Route("api/v1/reports")]
[RequireTenantHeader]
public sealed class ReportingController(IRequestTransaction tx, IRevenueQueries revenueQueries, IStockQueries stockQueries) : RetailController(tx)
{
    /// <summary>
    /// Báo cáo doanh thu và số đơn đã xuất theo ngày và kênh bán trong khoảng thời gian.
    /// </summary>
    [HttpGet("sales")]
    public Task<IActionResult> Sales(
        [FromQuery, BindRequired] Guid branchId,
        [FromQuery, BindRequired] DateOnly from,
        [FromQuery, BindRequired] DateOnly to) =>
        AtBranch(branchId, "read", async scope =>
        {
            if (from > to) throw new BusinessRuleException("Ngày bắt đầu phải trước hoặc bằng ngày kết thúc.");
            return Ok(await revenueQueries.Get(scope, from, to));
        });

    /// <summary>
    /// Báo cáo tổng hợp tồn kho hiện tại tại chi nhánh (tổng SKU, tổng tồn thực tế, đang giữ, khả dụng và danh sách hết hàng).
    /// </summary>
    [HttpGet("inventory")]
    public Task<IActionResult> Inventory([FromQuery, BindRequired] Guid branchId) =>
        AtBranch(branchId, "read", async scope =>
        {
            var items = (await stockQueries.List(scope)).ToArray();
            return Ok(new
            {
                branchId,
                totalSkus = items.Length,
                totalOnHand = items.Sum(i => i.OnHand),
                totalReserved = items.Sum(i => i.Reserved),
                totalAvailable = items.Sum(i => i.Available),
                outOfStockSkus = items.Count(i => i.Active && i.Available <= 0),
                items
            });
        });
}
