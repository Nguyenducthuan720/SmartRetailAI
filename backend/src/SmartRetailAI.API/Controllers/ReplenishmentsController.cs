using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using SmartRetailAI.BuildingBlocks.Application;
using SmartRetailAI.Modules.Replenishment.Application;

namespace SmartRetailAI.API.Controllers;

public record GenerateReplenishmentRequest(
    Guid BranchId,
    int HorizonDays = 10,
    int? CoverageDays = null,
    int LeadDays = 7,
    int? SafetyStock = null,
    string Source = "postgres",
    bool Persist = true,
    Guid? ProductId = null);

public record ApproveReplenishmentRequest(DateOnly ExpectedOn);

/// <summary>
/// Quản lý đề xuất nhập hàng (Replenishment): tạo đề xuất từ AI, duyệt đặt hàng, xác nhận nhận hàng và hủy.
/// </summary>
[Route("api/v1/replenishments")]
[RequireTenantHeader]
public sealed class ReplenishmentsController(
    IRequestTransaction tx,
    IReplenishmentQueries queries,
    ReplenishmentCommands commands) : RetailController(tx)
{
    /// <summary>
    /// Liệt kê các đề xuất nhập hàng theo chi nhánh (có thể lọc theo status: proposed, ordered, received, cancelled).
    /// </summary>
    [HttpGet]
    public Task<IActionResult> List(
        [FromQuery, BindRequired] Guid branchId,
        [FromQuery] string? status = null, [FromQuery] Guid? productId = null) =>
        AtBranch(branchId, "read", async scope => Ok(await queries.List(scope, status, productId)));

    /// <summary>
    /// Xem chi tiết một đề xuất nhập hàng cùng căn cứ tính toán (tồn khả dụng, hàng đang về, dự báo, tồn an toàn).
    /// </summary>
    [HttpGet("{id:guid}")]
    public Task<IActionResult> Get(Guid id, [FromQuery, BindRequired] Guid branchId) =>
        AtBranch(branchId, "read", async scope => Ok(await queries.Get(scope, id)));

    /// <summary>
    /// Đọc tồn kho hiện tại và hàng đang về tại chi nhánh, gọi AI Service tính toán và tạo đề xuất nhập hàng.
    /// </summary>
    [HttpPost("generate")]
    public Task<IActionResult> Generate(GenerateReplenishmentRequest body, CancellationToken ct) =>
        AtBranch(body.BranchId, "stock", async scope =>
        {
            var input = new GenerateReplenishmentInput(
                body.HorizonDays,
                body.CoverageDays,
                body.LeadDays,
                body.SafetyStock,
                body.Source,
                body.Persist,
                body.ProductId);
            return Ok(await commands.Generate(scope, input, ct));
        });

    /// <summary>
    /// Duyệt đề xuất nhập hàng và ghi nhận ngày dự kiến nhận (proposed -> ordered).
    /// </summary>
    [HttpPost("{id:guid}/approve")]
    public Task<IActionResult> Approve(
        Guid id,
        [FromQuery, BindRequired] Guid branchId,
        ApproveReplenishmentRequest body) =>
        AtBranch(branchId, "stock", async scope => Ok(await commands.Approve(scope, id, body.ExpectedOn)));

    /// <summary>
    /// Xác nhận đã nhận đủ hàng từ đề xuất đã duyệt (ordered -> received, tự động ghi nhập kho vào Stock Ledger).
    /// </summary>
    [HttpPost("{id:guid}/receive")]
    public Task<IActionResult> Receive(Guid id, [FromQuery, BindRequired] Guid branchId) =>
        AtBranch(branchId, "stock", async scope => Ok(await commands.Receive(scope, id)));

    /// <summary>
    /// Hủy đề xuất nhập hàng chưa nhận (proposed/ordered -> cancelled).
    /// </summary>
    [HttpPost("{id:guid}/cancel")]
    public Task<IActionResult> Cancel(Guid id, [FromQuery, BindRequired] Guid branchId) =>
        AtBranch(branchId, "stock", async scope => Ok(await commands.Cancel(scope, id)));
}
