using SmartRetailAI.BuildingBlocks.Application;

namespace SmartRetailAI.Modules.Orders.Application;

public record OrderSummary(Guid Id, string Channel, string? ExternalRef, string Status, DateTime CreatedAt, decimal Total);
public record LineSummary(string Sku, string Name, int Quantity, decimal UnitPrice);
public record OrderDetail(OrderSummary Order, IEnumerable<LineSummary> Lines);
public record DispatchQueue(long Total, int PageSize, IEnumerable<OrderSummary> Items);

public interface IOrderQueries
{
    Task<IEnumerable<OrderSummary>> List(BranchScope scope);
    Task<DispatchQueue> GetDispatchQueue(BranchScope scope, int page);
    Task<OrderDetail> Get(BranchScope scope, Guid id);
}
