namespace SmartRetailAI.Modules.Tenants.Application;

public record TenantSummary(Guid Id, string Name);
public record TenantDetail(Guid Id, string Name, bool IsOwner);
public record BranchGrant(Guid BranchId, bool CanSell, bool CanStock);
public record TenantMember(Guid Subject, string Email, bool IsOwner, IEnumerable<BranchGrant> Branches);

public interface ITenantQueries
{
    Task<IEnumerable<TenantSummary>> List();
    Task<TenantDetail> GetById(Guid id);
    Task<IEnumerable<TenantMember>> Members();
}

public interface ITenantWriter
{
    Task<TenantSummary> Create(string name);
    Task SetAccess(string email, BranchGrant grant);
}
