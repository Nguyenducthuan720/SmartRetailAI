namespace SmartRetailAI.Modules.Products.Application;

public record CategorySummary(Guid Id, string Name);

public record ProductSummary(
    Guid Id,
    string Sku,
    string Name,
    Guid? CategoryId,
    string? CategoryName,
    bool IsActive,
    int? DefaultLeadDays);

public record UpsertProductInput(
    string Sku,
    string Name,
    Guid? CategoryId,
    bool IsActive = true,
    int? DefaultLeadDays = null);

public interface IProductQueries
{
    Task<IEnumerable<CategorySummary>> ListCategories(Guid tenantId);
    Task<IEnumerable<ProductSummary>> ListProducts(Guid tenantId, string? search, bool? active);
    Task<ProductSummary> GetProduct(Guid tenantId, Guid id);
}

public interface IProductWriter
{
    Task<CategorySummary> CreateCategory(Guid tenantId, string name);
    Task<CategorySummary> UpdateCategory(Guid tenantId, Guid id, string name);
    Task<ProductSummary> CreateProduct(Guid tenantId, UpsertProductInput input);
    Task<ProductSummary> UpdateProduct(Guid tenantId, Guid id, UpsertProductInput input);
    Task<ProductSummary> SetProductStatus(Guid tenantId, Guid id, bool isActive);
}
