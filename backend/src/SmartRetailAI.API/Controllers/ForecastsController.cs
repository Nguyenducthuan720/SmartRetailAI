using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using SmartRetailAI.BuildingBlocks.Application;
using SmartRetailAI.Modules.Forecasting.Application;

namespace SmartRetailAI.API.Controllers;

public record GenerateForecastRequest(Guid BranchId, int HorizonDays = 7, string Source = "postgres");

/// <summary>
/// Quản lý và kích hoạt dự báo nhu cầu bán hàng (Demand Forecasting) thông qua AI Service.
/// </summary>
[Route("api/v1/forecasts")]
[RequireTenantHeader]
public sealed class ForecastsController(
    IRequestTransaction tx,
    IForecastQueries queries,
    ForecastCommands commands) : RetailController(tx)
{
    /// <summary>
    /// Liệt kê các lần dự báo đã lưu theo chi nhánh (có thể lọc theo productId).
    /// </summary>
    [HttpGet]
    public Task<IActionResult> List(
        [FromQuery, BindRequired] Guid branchId,
        [FromQuery] Guid? productId = null) =>
        AtBranch(branchId, "read", async scope => Ok(await queries.List(scope, productId)));

    /// <summary>
    /// Xem chi tiết dự báo từng ngày (predictedUnits, p10, p90) của một SKU tại chi nhánh.
    /// </summary>
    [HttpGet("{productId:guid}")]
    public Task<IActionResult> Get(
        Guid productId,
        [FromQuery, BindRequired] Guid branchId,
        [FromQuery, BindRequired] DateOnly asOf,
        [FromQuery, BindRequired] string modelVersion) =>
        AtBranch(branchId, "read", async scope => Ok(await queries.Get(scope, productId, asOf, modelVersion)));

    /// <summary>
    /// Kích hoạt AI Service chạy dự báo mới nhất cho dữ liệu hiện tại.
    /// </summary>
    [HttpPost("generate")]
    public Task<IActionResult> Generate(GenerateForecastRequest body, CancellationToken ct) =>
        AtBranch(body.BranchId, "stock", async scope =>
        {
            var result = await commands.Generate(scope, new GenerateForecastInput(body.HorizonDays, body.Source), ct);
            return Ok(result);
        });
}
