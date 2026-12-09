using SmartRetailAI.BuildingBlocks.Domain;

namespace SmartRetailAI.Modules.Inventory.Domain;

public record StockMovement(Guid Id, Guid ProductId, string Kind, int Quantity, Guid? ToBranchId, string? Note)
{
    public void Validate(Guid branchId)
    {
        if (Id == Guid.Empty || ProductId == Guid.Empty || Quantity == 0 ||
            Kind is not ("receipt" or "adjust" or "transfer") || (Kind != "adjust" && Quantity < 0) ||
            (Kind == "adjust" && string.IsNullOrWhiteSpace(Note)) ||
            (Kind == "transfer") != ToBranchId.HasValue || ToBranchId == branchId)
            throw new BusinessRuleException("Kiểm tra loại giao dịch, số lượng, kho đích và lý do kiểm kê.");
    }
}
