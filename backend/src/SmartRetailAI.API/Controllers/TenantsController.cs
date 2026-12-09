using Microsoft.AspNetCore.Mvc;
using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using SmartRetailAI.BuildingBlocks.Application;
using SmartRetailAI.Modules.Tenants.Application;

namespace SmartRetailAI.API.Controllers;

public record CreateTenantRequest(string Name);
public record StaffAccessRequest([EmailAddress, MaxLength(256)] string Email, Guid BranchId,
    [property: JsonRequired] bool CanSell, [property: JsonRequired] bool CanStock);

/// <summary>
/// Quản lý doanh nghiệp (Tenant) mà người dùng đang tham gia.
/// </summary>
[Route("api/v1/tenants")]
public sealed class TenantsController(
    IRequestTransaction tx,
    ITenantQueries queries,
    ITenantWriter writer) : RetailController(tx)
{
    /// <summary>
    /// Lấy danh sách doanh nghiệp (Tenant) của người dùng hiện tại.
    /// Dùng ID trả về cho header X-Tenant-Id ở các API nghiệp vụ khác.
    /// </summary>
    [HttpGet("me")]
    public Task<IActionResult> MyTenants() => Run(null, null, "read", async () => Ok(await queries.List()));

    /// <summary>
    /// Tạo doanh nghiệp (Tenant) mới và tự động gắn tài khoản hiện tại làm chủ sở hữu (owner).
    /// </summary>
    [HttpPost]
    public Task<IActionResult> Create(CreateTenantRequest body) =>
        Run(null, null, "read", async () =>
        {
            var created = await writer.Create(body.Name);
            return StatusCode(StatusCodes.Status201Created, created);
        });

    /// <summary>
    /// Xem thông tin chi tiết một doanh nghiệp mà người dùng là thành viên.
    /// </summary>
    [HttpGet("{id:guid}")]
    public Task<IActionResult> GetById(Guid id) =>
        Run(id, null, "read", async () => Ok(await queries.GetById(id)));

    /// <summary>Liệt kê nhân viên và phân quyền chi nhánh của doanh nghiệp hiện tại.</summary>
    [HttpGet("members"), RequireTenantHeader]
    public Task<IActionResult> Members() => AtTenant("owner", async _ => Ok(await queries.Members()));

    /// <summary>Cấp hoặc sửa quyền tại một chi nhánh. Tắt cả hai quyền để thu hồi quyền chi nhánh.</summary>
    [HttpPost("members"), RequireTenantHeader]
    public Task<IActionResult> SetAccess(StaffAccessRequest body) => AtTenant("owner", async _ =>
    {
        await writer.SetAccess(body.Email, new BranchGrant(body.BranchId, body.CanSell, body.CanStock));
        return NoContent();
    });
}
