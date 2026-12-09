namespace SmartRetailAI.Modules.Warehouses.Application;

public record BranchSummary(Guid Id, string Name, bool CanSell, bool CanStock);

public interface IBranchQueries
{
    Task<IEnumerable<BranchSummary>> List();
}

public interface IBranchWriter
{
    Task<BranchSummary> Create(Guid tenantId, string name);
    Task<BranchSummary> Update(Guid tenantId, Guid id, string name);
}
