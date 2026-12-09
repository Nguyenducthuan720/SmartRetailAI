using SmartRetailAI.BuildingBlocks.Domain;

namespace SmartRetailAI.Modules.Orders.Domain;

public record SaleLine(Guid ProductId, int Quantity, decimal UnitPrice);

public record OrderDraft(Guid Id, string Channel, string? ExternalRef, SaleLine[]? Lines)
{
    public void ValidateHeader()
    {
        if (Id == Guid.Empty || Channel is not ("facebook" or "tiktok" or "zalo" or "website"))
            throw new BusinessRuleException("Mã đơn hoặc kênh bán không hợp lệ.");
    }

    public static void ValidateLines(SaleLine[]? lines)
    {
        if (lines is not { Length: > 0 } || lines.Any(l => l is null || l.ProductId == Guid.Empty ||
            l.Quantity <= 0 || l.UnitPrice < 0 || decimal.Round(l.UnitPrice, 2) != l.UnitPrice) ||
            lines.Select(l => l.ProductId).Distinct().Count() != lines.Length)
            throw new BusinessRuleException("Mỗi SKU cần một dòng, số lượng dương và đơn giá hợp lệ.");
    }
}
