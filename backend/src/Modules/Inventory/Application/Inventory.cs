using SmartRetailAI.BuildingBlocks.Application;
using SmartRetailAI.Modules.Inventory.Domain;

namespace SmartRetailAI.Modules.Inventory.Application;

public record StockItem(Guid Id, string Sku, string Name, bool Active, int OnHand, int Reserved, int Available);
public record StockEventSummary(
    Guid Id,
    Guid ProductId,
    string Sku,
    string ProductName,
    string Kind,
    int Quantity,
    Guid? ToBranchId,
    Guid? OrderId,
    DateTimeOffset OccurredAt,
    string? Note);

public interface IStockQueries
{
    Task<IEnumerable<StockItem>> List(BranchScope scope);
    Task<IEnumerable<StockEventSummary>> ListEvents(BranchScope scope, Guid? productId = null);
}
public interface IStockWriter { Task Insert(BranchScope scope, StockMovement movement); }

public sealed class InventoryCommands(IStockWriter store)
{
    public Task Record(BranchScope scope, StockMovement movement)
    {
        movement.Validate(scope.BranchId);
        return store.Insert(scope, movement);
    }
}
