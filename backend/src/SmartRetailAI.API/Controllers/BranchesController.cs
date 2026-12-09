using Microsoft.AspNetCore.Mvc;
using SmartRetailAI.BuildingBlocks.Application;
using SmartRetailAI.Modules.Warehouses.Application;

namespace SmartRetailAI.API.Controllers;

public record UpsertBranchRequest(string Name);

/// <summary>
/// Quản lý chi nhánh và kho mặc định trong doanh nghiệp hiện tại.
/// </summary>
[Route("api/v1/branches")]
[RequireTenantHeader]
public sealed class BranchesController(
    IRequestTransaction tx,
    IBranchQueries queries,
    IBranchWriter writer) : RetailController(tx)
{
    /// <summary>
    /// Lấy danh sách chi nhánh mà người dùng có quyền truy cập trong Tenant hiện tại.
    /// </summary>
    [HttpGet]
    public Task<IActionResult> List() => AtTenant("read", async _ => Ok(await queries.List()));

    /// <summary>
    /// Tạo chi nhánh (kho mặc định) mới trong Tenant hiện tại (yêu cầu quyền chủ doanh nghiệp).
    /// </summary>
    [HttpPost]
    public Task<IActionResult> Create(UpsertBranchRequest body) =>
        AtTenant("read", async tenantId =>
        {
            var created = await writer.Create(tenantId, body.Name);
            return StatusCode(StatusCodes.Status201Created, created);
        });

    /// <summary>
    /// Cập nhật tên chi nhánh trong Tenant hiện tại (yêu cầu quyền chủ doanh nghiệp).
    /// </summary>
    [HttpPut("{id:guid}")]
    public Task<IActionResult> Update(Guid id, UpsertBranchRequest body) =>
        AtTenant("read", async tenantId => Ok(await writer.Update(tenantId, id, body.Name)));
}
