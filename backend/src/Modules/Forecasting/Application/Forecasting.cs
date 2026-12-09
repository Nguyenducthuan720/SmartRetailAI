using SmartRetailAI.BuildingBlocks.Application;
using SmartRetailAI.BuildingBlocks.Domain;

namespace SmartRetailAI.Modules.Forecasting.Application;

public record ForecastSummary(
    Guid BranchId,
    Guid ProductId,
    string Sku,
    string ProductName,
    DateOnly AsOf,
    string ModelVersion,
    DateTime CreatedAt,
    int HorizonDays,
    decimal TotalPredictedUnits);

public record ForecastDayItem(
    DateOnly ForecastDate,
    decimal PredictedUnits,
    decimal? P10,
    decimal? P90);

public record ForecastDetail(
    ForecastSummary Header,
    IEnumerable<ForecastDayItem> Days);

public record GenerateForecastInput(
    int HorizonDays = 7,
    string Source = "postgres");

public record GeneratedSeriesItem(
    string TenantId,
    string BranchId,
    string ProductId,
    string Sku,
    DateOnly AsOf,
    string ModelVersion,
    IReadOnlyList<ForecastDayItem> Days);

public record GeneratedForecastResult(
    string Source,
    DateOnly AsOf,
    int HorizonDays,
    string ModelVersion,
    bool Persisted,
    IReadOnlyList<GeneratedSeriesItem> Series);

public interface IForecastQueries
{
    Task<IEnumerable<ForecastSummary>> List(BranchScope scope, Guid? productId = null);
    Task<ForecastDetail> Get(BranchScope scope, Guid productId, DateOnly asOf, string modelVersion);
}

public interface IAiForecastClient
{
    Task<GeneratedForecastResult> GenerateLatest(BranchScope scope, GenerateForecastInput input, CancellationToken ct);
}

public sealed class ForecastCommands(IAiForecastClient aiClient)
{
    public static void ValidateGenerate(GenerateForecastInput input)
    {
        if (input.HorizonDays is < 1 or > 28)
            throw new BusinessRuleException("Số ngày dự báo (horizonDays) phải từ 1 đến 28.");
        if (input.Source is not ("auto" or "m5" or "synthetic" or "postgres"))
            throw new BusinessRuleException("Nguồn dự báo phải là postgres, auto, m5 hoặc synthetic.");
    }

    public Task<GeneratedForecastResult> Generate(BranchScope scope, GenerateForecastInput input, CancellationToken ct)
    {
        ValidateGenerate(input);
        return aiClient.GenerateLatest(scope, input, ct);
    }
}
