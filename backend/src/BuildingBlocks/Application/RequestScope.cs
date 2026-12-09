namespace SmartRetailAI.BuildingBlocks.Application;

public record BranchScope(Guid TenantId, Guid BranchId);

public interface IRequestTransaction
{
    Task<T> Run<T>(Guid subject, Guid? tenantId, Guid? branchId, string permission,
        Func<Task<T>> operation, CancellationToken cancellation);
}

public enum Failure { NotFound, Forbidden, Conflict }
public sealed class ApplicationFailure(Failure kind, string message) : Exception(message)
{
    public Failure Kind { get; } = kind;
}
