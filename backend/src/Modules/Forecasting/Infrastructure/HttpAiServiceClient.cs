using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using SmartRetailAI.BuildingBlocks.Application;
using SmartRetailAI.BuildingBlocks.Domain;
using SmartRetailAI.Modules.Forecasting.Application;
using SmartRetailAI.Modules.Replenishment.Application;

namespace SmartRetailAI.Modules.Forecasting.Infrastructure;

public sealed class HttpAiServiceClient(HttpClient http) : IAiForecastClient, IAiReplenishmentClient
{
    private static readonly JsonSerializerOptions SnakeJson = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public async Task<GeneratedForecastResult> GenerateLatest(BranchScope scope, GenerateForecastInput input, CancellationToken ct)
    {
        var payload = new
        {
            tenant_id = scope.TenantId,
            branch_id = scope.BranchId,
            horizon_days = input.HorizonDays,
            source = input.Source,
        };

        var dto = await PostAsync<AiLatestForecastDto>("/api/forecasting/latest", payload, ct);
        if (dto.Series.Any(s => !Guid.TryParse(s.TenantId, out var tenant) || tenant != scope.TenantId ||
                                !Guid.TryParse(s.BranchId, out var branch) || branch != scope.BranchId))
            throw new ApplicationFailure(Failure.Conflict, "AI Service trả về dự báo ngoài chi nhánh yêu cầu.");
        return new GeneratedForecastResult(
            dto.Source,
            dto.AsOf,
            dto.HorizonDays,
            dto.ModelVersion,
            dto.Persisted,
            dto.Series.Select(s => new GeneratedSeriesItem(
                s.TenantId, s.BranchId, s.ProductId, s.Sku, s.AsOf, s.ModelVersion,
                s.Days.Select(d => new ForecastDayItem(d.ForecastDate, d.PredictedUnits, d.P10, d.P90)).ToArray()
            )).ToArray());
    }

    public async Task<ReplenishmentProposalResult> Propose(
        IReadOnlyList<StockSnapshotInput> snapshots,
        GenerateReplenishmentInput input,
        CancellationToken ct)
    {
        var payload = new
        {
            snapshots = snapshots.Select(s => new
            {
                tenant_id = s.TenantId.ToString(),
                branch_id = s.BranchId.ToString(),
                product_id = s.ProductId.ToString(),
                available = s.Available,
                inbound = s.Inbound,
                lead_days = s.LeadDays,
            }),
            horizon_days = input.HorizonDays,
            coverage_days = input.CoverageDays,
            lead_days = input.LeadDays,
            safety_stock = input.SafetyStock,
            source = input.Source,
            persist = input.Persist,
        };

        var dto = await PostAsync<AiProposalResponseDto>("/api/forecasting/propose", payload, ct);
        return new ReplenishmentProposalResult(
            dto.Source,
            dto.Persisted,
            dto.Proposals.Select(p => new ReplenishmentProposalItem(
                p.TenantId, p.BranchId, p.ProductId, p.Sku, p.AsOf, p.ModelVersion,
                p.AvailableSnapshot, p.InboundSnapshot, p.LeadDays, p.CoverageDays,
                p.ForecastDemand, p.SafetyStock, p.OrderBy, p.Quantity, p.Reason, p.ReplenishmentId
            )).ToArray(),
            dto.Skipped);
    }

    private async Task<T> PostAsync<T>(string path, object payload, CancellationToken ct)
    {
        HttpResponseMessage response;
        try
        {
            response = await http.PostAsJsonAsync(path, payload, SnakeJson, ct);
        }
        catch (HttpRequestException)
        {
            throw new ApplicationFailure(Failure.Conflict, "Không thể kết nối tới AI Service. Hãy kiểm tra ai-service đang chạy.");
        }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new ApplicationFailure(Failure.Conflict, "AI Service phản hồi quá thời gian cho phép.");
        }

        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync(ct);
            var detail = ExtractDetail(body) ?? $"AI Service trả về mã lỗi {(int)response.StatusCode}.";
            if ((int)response.StatusCode is 400 or 422)
                throw new BusinessRuleException(detail);
            throw new ApplicationFailure(Failure.Conflict, detail);
        }

        return await response.Content.ReadFromJsonAsync<T>(SnakeJson, ct)
            ?? throw new ApplicationFailure(Failure.Conflict, "AI Service trả về dữ liệu rỗng.");
    }

    private static string? ExtractDetail(string body)
    {
        if (string.IsNullOrWhiteSpace(body)) return null;
        try
        {
            using var doc = JsonDocument.Parse(body);
            if (doc.RootElement.TryGetProperty("detail", out var detail) && detail.ValueKind == JsonValueKind.String)
                return detail.GetString();
            if (doc.RootElement.TryGetProperty("message", out var msg) && msg.ValueKind == JsonValueKind.String)
                return msg.GetString();
        }
        catch (JsonException) { }
        return null;
    }

    private sealed record AiForecastDayDto(DateOnly ForecastDate, decimal PredictedUnits, decimal? P10, decimal? P90);
    private sealed record AiSeriesDto(string TenantId, string BranchId, string ProductId, string Sku, DateOnly AsOf, string ModelVersion, List<AiForecastDayDto> Days);
    private sealed record AiLatestForecastDto(string Source, DateOnly AsOf, int HorizonDays, string ModelVersion, bool Persisted, List<AiSeriesDto> Series);
    private sealed record AiProposalDto(
        string TenantId, string BranchId, string ProductId, string Sku, DateOnly AsOf, string ModelVersion,
        int AvailableSnapshot, int InboundSnapshot, int LeadDays, int CoverageDays,
        decimal ForecastDemand, int SafetyStock, DateOnly OrderBy, int Quantity, string Reason, string? ReplenishmentId);
    private sealed record AiProposalResponseDto(string Source, bool Persisted, List<AiProposalDto> Proposals, int Skipped);
}
