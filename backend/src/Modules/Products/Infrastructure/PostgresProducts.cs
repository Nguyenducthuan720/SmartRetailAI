using Dapper;
using SmartRetailAI.BuildingBlocks.Application;
using SmartRetailAI.BuildingBlocks.Domain;
using SmartRetailAI.BuildingBlocks.Infrastructure;
using SmartRetailAI.Modules.Products.Application;

namespace SmartRetailAI.Modules.Products.Infrastructure;

public sealed class PostgresProducts(RetailDb db) : IProductQueries, IProductWriter
{
    public Task<IEnumerable<CategorySummary>> ListCategories(Guid tenantId) =>
        db.Connection.QueryAsync<CategorySummary>("""
            SELECT id, name
            FROM retail.category
            WHERE tenant_id = @tenantId
            ORDER BY name, id
            """, new { tenantId });

    public Task<IEnumerable<ProductSummary>> ListProducts(Guid tenantId, string? search, bool? active)
    {
        var pattern = string.IsNullOrWhiteSpace(search) ? null : $"%{search.Trim()}%";
        return db.Connection.QueryAsync<ProductSummary>("""
            SELECT p.id, p.sku, p.name, p.category_id AS "categoryId", c.name AS "categoryName",
                   p.is_active AS "isActive", p.default_lead_days AS "defaultLeadDays"
            FROM retail.product p
            LEFT JOIN retail.category c ON (c.tenant_id, c.id) = (p.tenant_id, p.category_id)
            WHERE p.tenant_id = @tenantId
              AND (@active::boolean IS NULL OR p.is_active = @active)
              AND (@pattern::text IS NULL OR p.sku ILIKE @pattern OR p.name ILIKE @pattern)
            ORDER BY p.sku, p.id
            """, new { tenantId, active, pattern });
    }

    public async Task<ProductSummary> GetProduct(Guid tenantId, Guid id) =>
        await db.Connection.QuerySingleOrDefaultAsync<ProductSummary>("""
            SELECT p.id, p.sku, p.name, p.category_id AS "categoryId", c.name AS "categoryName",
                   p.is_active AS "isActive", p.default_lead_days AS "defaultLeadDays"
            FROM retail.product p
            LEFT JOIN retail.category c ON (c.tenant_id, c.id) = (p.tenant_id, p.category_id)
            WHERE p.tenant_id = @tenantId AND p.id = @id
            """, new { tenantId, id })
        ?? throw new ApplicationFailure(Failure.NotFound, "Không tìm thấy sản phẩm.");

    public async Task<CategorySummary> CreateCategory(Guid tenantId, string name)
    {
        var trimmed = name?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(trimmed))
            throw new BusinessRuleException("Tên danh mục không được để trống.");

        var id = Guid.NewGuid();
        return await db.Connection.QuerySingleAsync<CategorySummary>("""
            INSERT INTO retail.category (tenant_id, id, name)
            VALUES (@tenantId, @id, @trimmed)
            RETURNING id, name
            """, new { tenantId, id, trimmed });
    }

    public async Task<CategorySummary> UpdateCategory(Guid tenantId, Guid id, string name)
    {
        var trimmed = name?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(trimmed))
            throw new BusinessRuleException("Tên danh mục không được để trống.");

        return await db.Connection.QuerySingleOrDefaultAsync<CategorySummary>("""
            UPDATE retail.category
            SET name = @trimmed
            WHERE tenant_id = @tenantId AND id = @id
            RETURNING id, name
            """, new { tenantId, id, trimmed })
            ?? throw new ApplicationFailure(Failure.NotFound, "Không tìm thấy danh mục hoặc bạn không có quyền cập nhật.");
    }

    public async Task<ProductSummary> CreateProduct(Guid tenantId, UpsertProductInput input)
    {
        var (sku, name) = ValidateProduct(input);
        var id = Guid.NewGuid();
        await db.Connection.ExecuteAsync("""
            INSERT INTO retail.product (tenant_id, id, sku, name, category_id, is_active, default_lead_days)
            VALUES (@tenantId, @id, @sku, @name, @categoryId, @isActive, @defaultLeadDays)
            """, new { tenantId, id, sku, name, input.CategoryId, input.IsActive, input.DefaultLeadDays });
        return await GetProduct(tenantId, id);
    }

    public async Task<ProductSummary> UpdateProduct(Guid tenantId, Guid id, UpsertProductInput input)
    {
        var (sku, name) = ValidateProduct(input);
        var count = await db.Connection.ExecuteAsync("""
            UPDATE retail.product
            SET sku = @sku, name = @name, category_id = @categoryId,
                is_active = @isActive, default_lead_days = @defaultLeadDays
            WHERE tenant_id = @tenantId AND id = @id
            """, new { tenantId, id, sku, name, input.CategoryId, input.IsActive, input.DefaultLeadDays });
        if (count == 0)
            throw new ApplicationFailure(Failure.NotFound, "Không tìm thấy sản phẩm hoặc bạn không có quyền cập nhật.");
        return await GetProduct(tenantId, id);
    }

    public async Task<ProductSummary> SetProductStatus(Guid tenantId, Guid id, bool isActive)
    {
        var count = await db.Connection.ExecuteAsync("""
            UPDATE retail.product
            SET is_active = @isActive
            WHERE tenant_id = @tenantId AND id = @id
            """, new { tenantId, id, isActive });
        if (count == 0)
            throw new ApplicationFailure(Failure.NotFound, "Không tìm thấy sản phẩm hoặc bạn không có quyền cập nhật.");
        return await GetProduct(tenantId, id);
    }

    private static (string Sku, string Name) ValidateProduct(UpsertProductInput input)
    {
        var sku = input.Sku?.Trim() ?? string.Empty;
        var name = input.Name?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(sku) || string.IsNullOrWhiteSpace(name))
            throw new BusinessRuleException("SKU và tên sản phẩm không được để trống.");
        if (input.DefaultLeadDays is < 0)
            throw new BusinessRuleException("Thời gian giao hàng mặc định không được âm.");
        return (sku, name);
    }
}
