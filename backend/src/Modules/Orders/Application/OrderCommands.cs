using SmartRetailAI.BuildingBlocks.Application;
using SmartRetailAI.BuildingBlocks.Domain;
using SmartRetailAI.Modules.Orders.Domain;

namespace SmartRetailAI.Modules.Orders.Application;

public interface IOrderWriter
{
    Task<bool> InsertHeader(BranchScope scope, OrderDraft draft, string source);
    Task InsertLines(BranchScope scope, Guid id, SaleLine[] lines);
    Task ChangeStatus(BranchScope scope, Guid id, string status);
    Task<IReadOnlyDictionary<string, Guid>> ProductIds(Guid tenantId);
}

public sealed class OrderCommands(IOrderWriter store)
{
    public async Task Create(BranchScope scope, OrderDraft draft)
    {
        draft.ValidateHeader();
        OrderDraft.ValidateLines(draft.Lines);
        if (!await store.InsertHeader(scope, draft, "manual"))
            throw new ApplicationFailure(Failure.Conflict, "Mã đơn đã tồn tại.");
        await store.InsertLines(scope, draft.Id, draft.Lines!);
    }

    public async Task<ImportResult> Import(BranchScope scope, string csv)
    {
        var rows = CsvOrders.Parse(csv);
        var products = await store.ProductIds(scope.TenantId);
        int created = 0, duplicates = 0;
        foreach (var order in rows.GroupBy(r => (r.Channel, r.Reference)))
        {
            var draft = new OrderDraft(Guid.NewGuid(), order.Key.Channel, order.Key.Reference, null);
            draft.ValidateHeader();
            if (!await store.InsertHeader(scope, draft, "csv"))
            {
                duplicates++;
                continue;
            }
            var lines = order.Select(row => new SaleLine(
                products.TryGetValue(row.Sku, out var id) ? id : throw new BusinessRuleException($"Không tìm thấy SKU {row.Sku}."),
                row.Quantity, row.Price)).ToArray();
            OrderDraft.ValidateLines(lines);
            await store.InsertLines(scope, draft.Id, lines);
            created++;
        }
        return new ImportResult(created, duplicates);
    }

    public Task ChangeStatus(BranchScope scope, Guid id, string status)
    {
        if (status is not ("confirmed" or "cancelled" or "shipped"))
            throw new BusinessRuleException("Trạng thái không hợp lệ.");
        return store.ChangeStatus(scope, id, status);
    }
}

public record ImportResult(int Created, int Duplicates);
