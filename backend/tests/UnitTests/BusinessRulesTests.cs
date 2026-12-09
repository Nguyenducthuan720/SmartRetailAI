using SmartRetailAI.BuildingBlocks.Application;
using SmartRetailAI.BuildingBlocks.Domain;
using SmartRetailAI.Modules.Forecasting.Application;
using SmartRetailAI.Modules.Inventory.Domain;
using SmartRetailAI.Modules.Orders.Domain;
using SmartRetailAI.Modules.Replenishment.Application;
using SmartRetailAI.Modules.Replenishment.Domain;
using Xunit;

public class BusinessRulesTests
{
    [Fact]
    public void RejectsTwoLinesForTheSameSku()
    {
        var line = new SaleLine(Guid.NewGuid(), 1, 59_000);
        Assert.Throws<BusinessRuleException>(() => OrderDraft.ValidateLines([line, line]));
    }

    [Fact]
    public void TransferRequiresADifferentWarehouse()
    {
        var source = Guid.NewGuid();
        var transfer = new StockMovement(Guid.NewGuid(), Guid.NewGuid(), "transfer", 1, source, null);
        Assert.Throws<BusinessRuleException>(() => transfer.Validate(source));
        (transfer with { ToBranchId = Guid.NewGuid() }).Validate(source);
    }

    [Fact]
    public void ForecastValidationEnforcesHorizonAndSourceBounds()
    {
        Assert.Throws<BusinessRuleException>(() => ForecastCommands.ValidateGenerate(new GenerateForecastInput(0, "auto")));
        Assert.Throws<BusinessRuleException>(() => ForecastCommands.ValidateGenerate(new GenerateForecastInput(29, "auto")));
        Assert.Throws<BusinessRuleException>(() => ForecastCommands.ValidateGenerate(new GenerateForecastInput(7, "invalid")));

        ForecastCommands.ValidateGenerate(new GenerateForecastInput(7, "auto"));
        ForecastCommands.ValidateGenerate(new GenerateForecastInput(14, "m5"));
        ForecastCommands.ValidateGenerate(new GenerateForecastInput(28, "synthetic"));
    }

    [Fact]
    public void ReplenishmentValidationEnforcesCoverageAndApprovalDate()
    {
        Assert.Throws<BusinessRuleException>(() => ReplenishmentRules.ValidateGenerate(10, 7, 5, null, "auto"));
        Assert.Throws<BusinessRuleException>(() => ReplenishmentRules.ValidateGenerate(10, 7, 10, -1, "auto"));
        Assert.Throws<BusinessRuleException>(() => ReplenishmentRules.ValidateGenerate(10, 7, 10, 5, "unknown"));
        ReplenishmentRules.ValidateGenerate(10, 7, 10, 5, "auto");

        var today = new DateOnly(2026, 12, 8);
        Assert.Throws<BusinessRuleException>(() => ReplenishmentRules.ValidateApprove(default, today));
        Assert.Throws<BusinessRuleException>(() => ReplenishmentRules.ValidateApprove(today.AddDays(-1), today));
        ReplenishmentRules.ValidateApprove(today, today);
        ReplenishmentRules.ValidateApprove(today.AddDays(3), today);
    }

    [Fact]
    public async Task ReplenishmentGenerateRejectsEmptyBranchAndForwardsSnapshots()
    {
        var scope = new BranchScope(Guid.NewGuid(), Guid.NewGuid());
        var fakeClient = new FakeAiReplenishmentClient();

        var emptyCommands = new ReplenishmentCommands(new FakeReplenishmentQueries([]), new FakeReplenishmentWriter(), fakeClient);
        await Assert.ThrowsAsync<BusinessRuleException>(() =>
            emptyCommands.Generate(scope, new GenerateReplenishmentInput(), CancellationToken.None));

        var snapshot = new StockSnapshotInput(scope.TenantId, scope.BranchId, Guid.NewGuid(), 4, 2, 5);
        var commands = new ReplenishmentCommands(new FakeReplenishmentQueries([snapshot]), new FakeReplenishmentWriter(), fakeClient);
        var result = await commands.Generate(scope, new GenerateReplenishmentInput(10, 10, 5, 2, "synthetic", false), CancellationToken.None);

        Assert.Equal("synthetic", result.Source);
        Assert.Single(fakeClient.ReceivedSnapshots);
        Assert.Equal(snapshot.ProductId, fakeClient.ReceivedSnapshots[0].ProductId);
    }

    private sealed class FakeReplenishmentQueries(IReadOnlyList<StockSnapshotInput> snapshots) : IReplenishmentQueries
    {
        public Task<IEnumerable<ReplenishmentSummary>> List(BranchScope scope, string? status = null, Guid? productId = null) =>
            Task.FromResult(Enumerable.Empty<ReplenishmentSummary>());
        public Task<ReplenishmentSummary> Get(BranchScope scope, Guid id) =>
            throw new NotImplementedException();
        public Task<IReadOnlyList<StockSnapshotInput>> ReadSnapshots(BranchScope scope) =>
            Task.FromResult(snapshots);
    }

    private sealed class FakeReplenishmentWriter : IReplenishmentWriter
    {
        public Task<ReplenishmentSummary> Approve(BranchScope scope, Guid id, DateOnly expectedOn) => throw new NotImplementedException();
        public Task<ReplenishmentSummary> Receive(BranchScope scope, Guid id) => throw new NotImplementedException();
        public Task<ReplenishmentSummary> Cancel(BranchScope scope, Guid id) => throw new NotImplementedException();
    }

    private sealed class FakeAiReplenishmentClient : IAiReplenishmentClient
    {
        public IReadOnlyList<StockSnapshotInput> ReceivedSnapshots { get; private set; } = [];

        public Task<ReplenishmentProposalResult> Propose(
            IReadOnlyList<StockSnapshotInput> snapshots,
            GenerateReplenishmentInput input,
            CancellationToken ct)
        {
            ReceivedSnapshots = snapshots;
            return Task.FromResult(new ReplenishmentProposalResult(input.Source, false, [], 0));
        }
    }
}
