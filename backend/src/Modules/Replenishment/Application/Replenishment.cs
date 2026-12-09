using SmartRetailAI.BuildingBlocks.Application;
using SmartRetailAI.BuildingBlocks.Domain;
using SmartRetailAI.Modules.Replenishment.Domain;

namespace SmartRetailAI.Modules.Replenishment.Application;

public record ReplenishmentSummary(
    Guid Id,
    Guid BranchId,
    Guid ProductId,
    string Sku,
    string ProductName,
    DateOnly AsOf,
    string ModelVersion,
    int AvailableSnapshot,
    int InboundSnapshot,
    int LeadDays,
    int CoverageDays,
    decimal ForecastDemand,
    int SafetyStock,
    DateOnly OrderBy,
    int Quantity,
    string Reason,
    string Status,
    DateOnly? ExpectedOn,
    Guid? ApprovedBy,
    DateTime CreatedAt);

public record StockSnapshotInput(
    Guid TenantId,
    Guid BranchId,
    Guid ProductId,
    int Available,
    int Inbound,
    int? LeadDays);

public record GenerateReplenishmentInput(
    int HorizonDays = 10,
    int? CoverageDays = null,
    int LeadDays = 7,
    int? SafetyStock = null,
    string Source = "postgres",
    bool Persist = true,
    Guid? ProductId = null);

public record ReplenishmentProposalItem(
    string TenantId,
    string BranchId,
    string ProductId,
    string Sku,
    DateOnly AsOf,
    string ModelVersion,
    int AvailableSnapshot,
    int InboundSnapshot,
    int LeadDays,
    int CoverageDays,
    decimal ForecastDemand,
    int SafetyStock,
    DateOnly OrderBy,
    int Quantity,
    string Reason,
    string? ReplenishmentId);

public record ReplenishmentProposalResult(
    string Source,
    bool Persisted,
    IReadOnlyList<ReplenishmentProposalItem> Proposals,
    int Skipped);

public interface IReplenishmentQueries
{
    Task<IEnumerable<ReplenishmentSummary>> List(BranchScope scope, string? status = null, Guid? productId = null);
    Task<ReplenishmentSummary> Get(BranchScope scope, Guid id);
    Task<IReadOnlyList<StockSnapshotInput>> ReadSnapshots(BranchScope scope);
}

public interface IReplenishmentWriter
{
    Task<ReplenishmentSummary> Approve(BranchScope scope, Guid id, DateOnly expectedOn);
    Task<ReplenishmentSummary> Receive(BranchScope scope, Guid id);
    Task<ReplenishmentSummary> Cancel(BranchScope scope, Guid id);
}

public interface IAiReplenishmentClient
{
    Task<ReplenishmentProposalResult> Propose(
        IReadOnlyList<StockSnapshotInput> snapshots,
        GenerateReplenishmentInput input,
        CancellationToken ct);
}

public sealed class ReplenishmentCommands(
    IReplenishmentQueries queries,
    IReplenishmentWriter writer,
    IAiReplenishmentClient aiClient)
{
    public async Task<ReplenishmentProposalResult> Generate(
        BranchScope scope,
        GenerateReplenishmentInput input,
        CancellationToken ct)
    {
        ReplenishmentRules.ValidateGenerate(input.HorizonDays, input.LeadDays, input.CoverageDays, input.SafetyStock, input.Source);
        var snapshots = await queries.ReadSnapshots(scope);
        if (input.ProductId is Guid productId)
            snapshots = snapshots.Where(s => s.ProductId == productId).ToArray();
        if (snapshots.Count == 0)
            throw new BusinessRuleException("Chi nhánh chưa có sản phẩm đang kinh doanh để tính đề xuất nhập hàng.");
        return await aiClient.Propose(snapshots, input, ct);
    }

    public Task<ReplenishmentSummary> Approve(BranchScope scope, Guid id, DateOnly expectedOn)
    {
        var todayVn = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));
        ReplenishmentRules.ValidateApprove(expectedOn, todayVn);
        return writer.Approve(scope, id, expectedOn);
    }

    public Task<ReplenishmentSummary> Receive(BranchScope scope, Guid id) =>
        writer.Receive(scope, id);

    public Task<ReplenishmentSummary> Cancel(BranchScope scope, Guid id) =>
        writer.Cancel(scope, id);
}
