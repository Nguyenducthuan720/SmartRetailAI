using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using SmartRetailAI.BuildingBlocks.Application;
using SmartRetailAI.Modules.Inventory.Application;
using SmartRetailAI.Modules.Inventory.Domain;

namespace SmartRetailAI.API.Controllers;

public record StockReceiptRequest(Guid BranchId, Guid ProductId, int Quantity, string? Note = null, Guid? Id = null);
public record StockTransferRequest(Guid BranchId, Guid ToBranchId, Guid ProductId, int Quantity, string? Note = null, Guid? Id = null);
public record StockAdjustmentRequest(Guid BranchId, Guid ProductId, int Quantity, string Note, Guid? Id = null);

/// <summary>
/// Quản lý tồn kho đa chi nhánh: tra cứu số dư, lịch sử biến động (Stock Ledger), nhập kho, chuyển kho và điều chỉnh kiểm kê.
/// </summary>
[Route("api/v1/inventory")]
[RequireTenantHeader]
public sealed class InventoryController(IRequestTransaction tx, IStockQueries queries, InventoryCommands commands) : RetailController(tx)
{
    /// <summary>
    /// Tra cứu tồn kho thực tế, đang giữ và khả dụng theo chi nhánh.
    /// </summary>
    [HttpGet]
    public Task<IActionResult> List([FromQuery, BindRequired] Guid branchId) =>
        AtBranch(branchId, "read", async scope => Ok(await queries.List(scope)));

    /// <summary>
    /// Tra cứu lịch sử biến động tồn kho (Stock Ledger) theo chi nhánh.
    /// </summary>
    [HttpGet("events")]
    public Task<IActionResult> ListEvents([FromQuery, BindRequired] Guid branchId, [FromQuery] Guid? productId = null) =>
        AtBranch(branchId, "read", async scope => Ok(await queries.ListEvents(scope, productId)));

    /// <summary>
    /// Nhập kho cho một sản phẩm tại chi nhánh.
    /// </summary>
    [HttpPost("receipts")]
    public Task<IActionResult> RecordReceipt(StockReceiptRequest body) =>
        AtBranch(body.BranchId, "stock", async scope =>
        {
            var id = body.Id is { } v && v != Guid.Empty ? v : Guid.NewGuid();
            var movement = new StockMovement(id, body.ProductId, "receipt", body.Quantity, null, body.Note);
            await commands.Record(scope, movement);
            return StatusCode(StatusCodes.Status201Created, new { id });
        });

    /// <summary>
    /// Chuyển kho giữa hai chi nhánh trong cùng Tenant.
    /// </summary>
    [HttpPost("transfers")]
    public Task<IActionResult> RecordTransfer(StockTransferRequest body) =>
        AtBranch(body.BranchId, "stock", async scope =>
        {
            var id = body.Id is { } v && v != Guid.Empty ? v : Guid.NewGuid();
            var movement = new StockMovement(id, body.ProductId, "transfer", body.Quantity, body.ToBranchId, body.Note);
            await commands.Record(scope, movement);
            return StatusCode(StatusCodes.Status201Created, new { id });
        });

    /// <summary>
    /// Điều chỉnh tồn kho sau kiểm kê (số lượng âm hoặc dương, bắt buộc có lý do trong Note).
    /// </summary>
    [HttpPost("adjustments")]
    public Task<IActionResult> RecordAdjustment(StockAdjustmentRequest body) =>
        AtBranch(body.BranchId, "stock", async scope =>
        {
            var id = body.Id is { } v && v != Guid.Empty ? v : Guid.NewGuid();
            var movement = new StockMovement(id, body.ProductId, "adjust", body.Quantity, null, body.Note);
            await commands.Record(scope, movement);
            return StatusCode(StatusCodes.Status201Created, new { id });
        });
}
