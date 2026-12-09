using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using SmartRetailAI.BuildingBlocks.Application;
using SmartRetailAI.Modules.Orders.Application;
using SmartRetailAI.Modules.Orders.Domain;

namespace SmartRetailAI.API.Controllers;

public record CreateOrderRequest(
    Guid BranchId,
    string Channel,
    string? ExternalRef,
    SaleLine[] Lines,
    Guid? Id = null);

public record ImportOrdersCsvRequest(Guid BranchId, string Csv);

/// <summary>
/// Quản lý đơn hàng đa kênh: tạo đơn nháp, xác nhận giữ hàng, hủy đơn, xuất kho và nhập CSV.
/// </summary>
[Route("api/v1/orders")]
[RequireTenantHeader]
public sealed class OrdersController(IRequestTransaction tx, OrderCommands commands, IOrderQueries queries) : RetailController(tx)
{
    /// <summary>
    /// Liệt kê đơn hàng theo chi nhánh.
    /// </summary>
    [HttpGet]
    public Task<IActionResult> List([FromQuery, BindRequired] Guid branchId) =>
        AtBranch(branchId, "read", async scope => Ok(await queries.List(scope)));

    /// <summary>Hàng chờ xuất kho của chi nhánh, ưu tiên đơn cũ nhất. Trang đầu tiên là 1.</summary>
    [HttpGet("dispatch-queue")]
    public Task<IActionResult> DispatchQueue([FromQuery, BindRequired] Guid branchId, [FromQuery] int page = 1) =>
        AtBranch(branchId, "read", async scope => Ok(await queries.GetDispatchQueue(scope, page)));

    /// <summary>
    /// Xem chi tiết đơn hàng cùng các dòng sản phẩm.
    /// </summary>
    [HttpGet("{id:guid}")]
    public Task<IActionResult> Get(Guid id, [FromQuery, BindRequired] Guid branchId) =>
        AtBranch(branchId, "read", async scope => Ok(await queries.Get(scope, id)));

    /// <summary>
    /// Tạo đơn hàng nháp (draft) tại chi nhánh.
    /// </summary>
    [HttpPost]
    public Task<IActionResult> Create(CreateOrderRequest body) =>
        AtBranch(body.BranchId, "sell", async scope =>
        {
            var id = body.Id is { } v && v != Guid.Empty ? v : Guid.NewGuid();
            var draft = new OrderDraft(id, body.Channel, body.ExternalRef, body.Lines);
            await commands.Create(scope, draft);
            return StatusCode(StatusCodes.Status201Created, new { id });
        });

    /// <summary>
    /// Xác nhận đơn hàng và giữ tồn kho (draft -> confirmed).
    /// </summary>
    [HttpPost("{id:guid}/confirm")]
    public Task<IActionResult> Confirm(Guid id, [FromQuery, BindRequired] Guid branchId) =>
        AtBranch(branchId, "sell", async scope =>
        {
            await commands.ChangeStatus(scope, id, "confirmed");
            return NoContent();
        });

    /// <summary>
    /// Hủy đơn hàng và giải phóng hàng đã giữ nếu có (draft/confirmed -> cancelled).
    /// </summary>
    [HttpPost("{id:guid}/cancel")]
    public Task<IActionResult> Cancel(Guid id, [FromQuery, BindRequired] Guid branchId) =>
        AtBranch(branchId, "sell", async scope =>
        {
            await commands.ChangeStatus(scope, id, "cancelled");
            return NoContent();
        });

    /// <summary>
    /// Xuất kho giao đơn hàng đã xác nhận (confirmed -> shipped).
    /// </summary>
    [HttpPost("{id:guid}/ship")]
    public Task<IActionResult> Ship(Guid id, [FromQuery, BindRequired] Guid branchId) =>
        AtBranch(branchId, "stock", async scope =>
        {
            await commands.ChangeStatus(scope, id, "shipped");
            return NoContent();
        });

    /// <summary>
    /// Nhập hàng loạt đơn hàng nháp từ nội dung CSV (hỗ trợ chống trùng theo channel + external_ref).
    /// </summary>
    [HttpPost("import")]
    public Task<IActionResult> Import(ImportOrdersCsvRequest body) =>
        AtBranch(body.BranchId, "sell", async scope => Ok(await commands.Import(scope, body.Csv)));
}
