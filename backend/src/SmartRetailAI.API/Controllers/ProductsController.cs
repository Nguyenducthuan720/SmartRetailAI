using Microsoft.AspNetCore.Mvc;
using SmartRetailAI.BuildingBlocks.Application;
using SmartRetailAI.Modules.Products.Application;

namespace SmartRetailAI.API.Controllers;

public record UpsertCategoryRequest(string Name);
public record UpdateProductStatusRequest(bool IsActive);

/// <summary>
/// Quản lý danh mục và sản phẩm (SKU) theo Tenant hiện tại.
/// </summary>
[Route("api/v1")]
[RequireTenantHeader]
public sealed class ProductsController(
    IRequestTransaction tx,
    IProductQueries queries,
    IProductWriter writer) : RetailController(tx)
{
    /// <summary>
    /// Lấy danh sách danh mục sản phẩm của Tenant hiện tại.
    /// </summary>
    [HttpGet("categories")]
    public Task<IActionResult> ListCategories() =>
        AtTenant("read", async tenantId => Ok(await queries.ListCategories(tenantId)));

    /// <summary>
    /// Tạo danh mục sản phẩm mới (yêu cầu quyền chủ doanh nghiệp).
    /// </summary>
    [HttpPost("categories")]
    public Task<IActionResult> CreateCategory(UpsertCategoryRequest body) =>
        AtTenant("read", async tenantId =>
        {
            var created = await writer.CreateCategory(tenantId, body.Name);
            return StatusCode(StatusCodes.Status201Created, created);
        });

    /// <summary>
    /// Cập nhật tên danh mục sản phẩm (yêu cầu quyền chủ doanh nghiệp).
    /// </summary>
    [HttpPut("categories/{id:guid}")]
    public Task<IActionResult> UpdateCategory(Guid id, UpsertCategoryRequest body) =>
        AtTenant("read", async tenantId => Ok(await writer.UpdateCategory(tenantId, id, body.Name)));

    /// <summary>
    /// Tìm kiếm và liệt kê sản phẩm (SKU) của Tenant hiện tại.
    /// </summary>
    [HttpGet("products")]
    public Task<IActionResult> ListProducts([FromQuery] string? search = null, [FromQuery] bool? active = null) =>
        AtTenant("read", async tenantId => Ok(await queries.ListProducts(tenantId, search, active)));

    /// <summary>
    /// Xem chi tiết một sản phẩm theo ID.
    /// </summary>
    [HttpGet("products/{id:guid}")]
    public Task<IActionResult> GetProduct(Guid id) =>
        AtTenant("read", async tenantId => Ok(await queries.GetProduct(tenantId, id)));

    /// <summary>
    /// Tạo sản phẩm (SKU) mới trong Tenant hiện tại (yêu cầu quyền chủ doanh nghiệp).
    /// </summary>
    [HttpPost("products")]
    public Task<IActionResult> CreateProduct(UpsertProductInput body) =>
        AtTenant("read", async tenantId =>
        {
            var created = await writer.CreateProduct(tenantId, body);
            return StatusCode(StatusCodes.Status201Created, created);
        });

    /// <summary>
    /// Cập nhật thông tin sản phẩm (SKU) (yêu cầu quyền chủ doanh nghiệp).
    /// </summary>
    [HttpPut("products/{id:guid}")]
    public Task<IActionResult> UpdateProduct(Guid id, UpsertProductInput body) =>
        AtTenant("read", async tenantId => Ok(await writer.UpdateProduct(tenantId, id, body)));

    /// <summary>
    /// Bật/tắt trạng thái kinh doanh của sản phẩm (SKU) (yêu cầu quyền chủ doanh nghiệp).
    /// </summary>
    [HttpPatch("products/{id:guid}/status")]
    public Task<IActionResult> UpdateProductStatus(Guid id, UpdateProductStatusRequest body) =>
        AtTenant("read", async tenantId => Ok(await writer.SetProductStatus(tenantId, id, body.IsActive)));
}
