using SmartRetailAI.BuildingBlocks.Domain;

namespace SmartRetailAI.Modules.Replenishment.Domain;

public static class ReplenishmentRules
{
    public static void ValidateGenerate(int horizonDays, int leadDays, int? coverageDays, int? safetyStock, string source)
    {
        if (horizonDays is < 1 or > 28)
            throw new BusinessRuleException("Số ngày dự báo (horizonDays) phải từ 1 đến 28.");
        if (leadDays is < 0 or > 90)
            throw new BusinessRuleException("Thời gian giao hàng (leadDays) phải từ 0 đến 90 ngày.");
        if (coverageDays is < 1 or > 28)
            throw new BusinessRuleException("Số ngày phủ hàng (coverageDays) phải từ 1 đến 28.");
        if (coverageDays.HasValue && coverageDays.Value < leadDays)
            throw new BusinessRuleException("Số ngày phủ hàng (coverageDays) phải lớn hơn hoặc bằng thời gian giao hàng (leadDays).");
        if (safetyStock is < 0 or > 100_000)
            throw new BusinessRuleException("Tồn kho an toàn (safetyStock) phải từ 0 đến 100.000.");
        if (source is not ("auto" or "m5" or "synthetic" or "postgres"))
            throw new BusinessRuleException("Nguồn dự báo phải là postgres, auto, m5 hoặc synthetic.");
    }

    public static void ValidateApprove(DateOnly expectedOn, DateOnly today)
    {
        if (expectedOn == default)
            throw new BusinessRuleException("Cần chọn ngày dự kiến nhận hàng (expectedOn).");
        if (expectedOn < today)
            throw new BusinessRuleException("Ngày dự kiến nhận hàng không được trước ngày hiện tại.");
    }
}
