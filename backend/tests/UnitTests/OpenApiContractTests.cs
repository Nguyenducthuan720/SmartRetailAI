using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.OpenApi;
using SmartRetailAI.API.Controllers;
using SmartRetailAI.API.Extensions;
using Swashbuckle.AspNetCore.Swagger;
using Xunit;

/// <summary>
/// Kiểm tra hợp đồng OpenAPI / Swagger UI cho toàn bộ REST API v1 (/api/v1/**).
/// Không cần kết nối database: generator đọc trực tiếp metadata từ MVC ApiExplorer.
/// </summary>
public class OpenApiContractTests
{
    private static OpenApiDocument Generate()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IWebHostEnvironment>(new StubEnvironment());
        services.AddControllers().AddApplicationPart(typeof(AuthController).Assembly);
        services.AddRetailOpenApi();
        using var provider = services.BuildServiceProvider();
        return provider.GetRequiredService<ISwaggerProvider>()
            .GetSwagger(OpenApiConfiguration.DocumentName);
    }

    private sealed class StubEnvironment : IWebHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Development";
        public string ApplicationName { get; set; } = typeof(AuthController).Assembly.GetName().Name!;
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
        public string WebRootPath { get; set; } = string.Empty;
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
    }

    private static string Normalise(string path) => Regex.Replace(path, @"\{([^:}]+):[^}]+\}", "{$1}");

    private static IEnumerable<(string Path, string Verb, OpenApiOperation Body)> Operations(OpenApiDocument document)
    {
        foreach (var path in document.Paths!)
            foreach (var entry in path.Value.Operations!)
                yield return (Normalise(path.Key), entry.Key.ToString().ToUpperInvariant(), entry.Value);
    }

    [Fact]
    public void DocumentExposesStandardV1Endpoints()
    {
        var present = Operations(Generate()).Select(op => $"{op.Verb} {op.Path}").ToHashSet(StringComparer.Ordinal);

        string[] expected =
        [
            "POST /api/v1/auth/register",
            "POST /api/v1/auth/login",
            "POST /api/v1/auth/refresh",
            "POST /api/v1/auth/logout",
            "GET /api/v1/tenants/me",
            "POST /api/v1/tenants",
            "GET /api/v1/tenants/{id}",
            "GET /api/v1/tenants/members",
            "POST /api/v1/tenants/members",
            "GET /api/v1/branches",
            "POST /api/v1/branches",
            "PUT /api/v1/branches/{id}",
            "GET /api/v1/categories",
            "POST /api/v1/categories",
            "PUT /api/v1/categories/{id}",
            "GET /api/v1/products",
            "POST /api/v1/products",
            "GET /api/v1/products/{id}",
            "PUT /api/v1/products/{id}",
            "PATCH /api/v1/products/{id}/status",
            "GET /api/v1/inventory",
            "GET /api/v1/inventory/events",
            "POST /api/v1/inventory/receipts",
            "POST /api/v1/inventory/transfers",
            "POST /api/v1/inventory/adjustments",
            "GET /api/v1/orders",
            "GET /api/v1/orders/{id}",
            "POST /api/v1/orders",
            "POST /api/v1/orders/{id}/confirm",
            "GET /api/v1/orders/dispatch-queue",
            "POST /api/v1/orders/{id}/cancel",
            "POST /api/v1/orders/{id}/ship",
            "POST /api/v1/orders/import",
            "GET /api/v1/reports/sales",
            "GET /api/v1/reports/inventory",
            "GET /api/v1/forecasts",
            "GET /api/v1/forecasts/{productId}",
            "POST /api/v1/forecasts/generate",
            "GET /api/v1/replenishments",
            "GET /api/v1/replenishments/{id}",
            "POST /api/v1/replenishments/generate",
            "POST /api/v1/replenishments/{id}/approve",
            "POST /api/v1/replenishments/{id}/receive",
            "POST /api/v1/replenishments/{id}/cancel",
        ];

        Assert.All(expected, operation => Assert.Contains(operation, present));
        Assert.DoesNotContain("POST /api/login", present);
        Assert.DoesNotContain("POST /api/logout", present);
    }

    [Fact]
    public void OnlyBearerSecuritySchemeIsDeclared()
    {
        var schemes = Generate().Components!.SecuritySchemes!;

        var pair = Assert.Single(schemes);
        Assert.Equal(OpenApiConfiguration.BearerScheme, pair.Key);
        Assert.Equal("Http", pair.Value.Type.ToString());
        Assert.Equal("bearer", pair.Value.Scheme);
    }

    [Fact]
    public void TenantScopedEndpointsDeclareRequiredTenantHeader()
    {
        var ops = Operations(Generate()).ToArray();

        static bool IsNonTenantScoped(string path) =>
            path.StartsWith("/api/v1/auth/", StringComparison.Ordinal) ||
            path == "/api/v1/tenants" ||
            path is "/api/v1/tenants/me" or "/api/v1/tenants/{id}";

        var tenantScoped = ops.Where(op => !IsNonTenantScoped(op.Path)).ToArray();
        Assert.NotEmpty(tenantScoped);

        Assert.All(tenantScoped, op =>
        {
            var header = op.Body.Parameters!.SingleOrDefault(
                p => string.Equals(p.Name, RetailController.TenantHeaderName, StringComparison.Ordinal));
            Assert.NotNull(header);
            Assert.True(header!.Required);
            Assert.Equal("Header", header.In.ToString());
        });

        var nonTenantScoped = ops.Where(op => IsNonTenantScoped(op.Path)).ToArray();
        Assert.NotEmpty(nonTenantScoped);

        Assert.All(nonTenantScoped, op =>
        {
            var header = op.Body.Parameters?.SingleOrDefault(
                p => string.Equals(p.Name, RetailController.TenantHeaderName, StringComparison.Ordinal));
            Assert.Null(header);
        });
    }

    [Fact]
    public void ActionsAreTaggedByTheirController()
    {
        var tags = Operations(Generate())
            .SelectMany(op => op.Body.Tags!)
            .Select(tag => tag.Name)
            .ToHashSet(StringComparer.Ordinal);

        string[] expected =
        [
            nameof(AuthController)[..^"Controller".Length],
            nameof(TenantsController)[..^"Controller".Length],
            nameof(BranchesController)[..^"Controller".Length],
            nameof(ProductsController)[..^"Controller".Length],
            nameof(InventoryController)[..^"Controller".Length],
            nameof(OrdersController)[..^"Controller".Length],
            nameof(ReportingController)[..^"Controller".Length],
            nameof(ForecastsController)[..^"Controller".Length],
            nameof(ReplenishmentsController)[..^"Controller".Length],
        ];

        Assert.All(expected, tag => Assert.Contains(tag, tags));
    }
}
