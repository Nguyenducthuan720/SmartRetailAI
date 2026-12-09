using SmartRetailAI.BuildingBlocks.Application;

namespace SmartRetailAI.Modules.Reporting.Application;

public record RevenueRow(string Day, string Channel, long Orders, decimal Total);
public interface IRevenueQueries { Task<IEnumerable<RevenueRow>> Get(BranchScope scope, DateOnly from, DateOnly to); }
