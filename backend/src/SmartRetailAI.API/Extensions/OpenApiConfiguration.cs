using System.Reflection;
using Microsoft.AspNetCore.Mvc.ApiExplorer;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.OpenApi;
using SmartRetailAI.API.Controllers;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace SmartRetailAI.API.Extensions;

/// <summary>
/// Cấu hình OpenAPI / Swagger UI chuẩn hóa cho toàn bộ REST API v1 (/api/v1/**).
/// </summary>
public static class OpenApiConfiguration
{
    public const string DocumentName = "v1";
    public const string BearerScheme = "Bearer";

    public static void AddRetailOpenApi(this IServiceCollection services)
    {
        services.AddSwaggerGen(options =>
        {
            options.SwaggerDoc(DocumentName, new OpenApiInfo
            {
                Title = "SmartRetailAI REST API",
                Version = DocumentName,
                Description = """
                    Nền tảng Multi-Tenant SaaS quản lý đơn hàng và tồn kho đa chi nhánh.

                    ### Hướng dẫn test nhanh trên Swagger UI
                    1. Gọi `POST /api/v1/auth/login` (hoặc `/register`) để lấy `accessToken`.
                    2. Bấm nút **Authorize** ở góc trên bên phải và dán `accessToken` (không cần gõ chữ `Bearer`).
                    3. Gọi `GET /api/v1/tenants/me` để lấy `id` doanh nghiệp (`X-Tenant-Id`).
                    4. Gọi `GET /api/v1/branches` (nhập `X-Tenant-Id`) để lấy `branchId`.
                    5. Thực hiện các nghiệp vụ: xem `products`, `inventory`, tạo đơn `POST /api/v1/orders`, xác nhận `confirm`, xuất kho `ship` và xem `reports`.
                    """,
            });

            var xmlFile = $"{Assembly.GetExecutingAssembly().GetName().Name}.xml";
            var xmlPath = Path.Combine(AppContext.BaseDirectory, xmlFile);
            if (File.Exists(xmlPath))
                options.IncludeXmlComments(xmlPath, includeControllerXmlComments: true);

            options.TagActionsBy(describe => describe.ActionDescriptor is ControllerActionDescriptor controller
                ? [controller.ControllerName]
                : [describe.GroupName ?? "Default"]);

            options.OrderActionsBy(describe => $"{OrderOf(describe)}|{describe.RelativePath}|{describe.HttpMethod}");
            options.SupportNonNullableReferenceTypes();

            options.AddSecurityDefinition(BearerScheme, new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "Bearer Token",
                Description = "Nhập accessToken nhận được từ POST /api/v1/auth/login (không kèm chữ Bearer).",
            });

            options.AddSecurityRequirement(_ => new OpenApiSecurityRequirement
            {
                { new OpenApiSecuritySchemeReference(BearerScheme), new List<string>() },
            });

            options.OperationFilter<TenantHeaderOperationFilter>();
        });
    }

    private static string OrderOf(ApiDescription describe)
    {
        var path = describe.RelativePath ?? string.Empty;
        if (path.StartsWith("api/v1/auth/login", StringComparison.Ordinal)) return "01";
        if (path.StartsWith("api/v1/auth/register", StringComparison.Ordinal)) return "02";
        if (path.StartsWith("api/v1/auth/refresh", StringComparison.Ordinal)) return "03";
        if (path.StartsWith("api/v1/auth/logout", StringComparison.Ordinal)) return "04";
        if (path.StartsWith("api/v1/tenants", StringComparison.Ordinal)) return "10";
        if (path.StartsWith("api/v1/branches", StringComparison.Ordinal)) return "20";
        if (path.StartsWith("api/v1/categories", StringComparison.Ordinal)) return "30";
        if (path.StartsWith("api/v1/products", StringComparison.Ordinal)) return "31";
        if (path.StartsWith("api/v1/inventory", StringComparison.Ordinal)) return "40";
        if (path.StartsWith("api/v1/orders", StringComparison.Ordinal)) return "50";
        if (path.StartsWith("api/v1/reports", StringComparison.Ordinal)) return "60";
        if (path.StartsWith("api/v1/forecasts", StringComparison.Ordinal)) return "70";
        if (path.StartsWith("api/v1/replenishments", StringComparison.Ordinal)) return "80";
        return "90";
    }
}

/// <summary>
/// Tự động khai báo header X-Tenant-Id trên Swagger cho mọi controller/endpoint có gắn [RequireTenantHeader].
/// </summary>
internal sealed class TenantHeaderOperationFilter : IOperationFilter
{
    public void Apply(OpenApiOperation operation, OperationFilterContext context)
    {
        var requiresTenant =
            context.MethodInfo.GetCustomAttribute<RequireTenantHeaderAttribute>() is not null ||
            context.MethodInfo.DeclaringType?.GetCustomAttribute<RequireTenantHeaderAttribute>() is not null;

        if (!requiresTenant) return;

        operation.Parameters ??= new List<IOpenApiParameter>();
        operation.Parameters.Add(new OpenApiParameter
        {
            Name = RetailController.TenantHeaderName,
            In = ParameterLocation.Header,
            Required = true,
            Description = "UUID của doanh nghiệp (Tenant) lấy từ GET /api/v1/tenants/me.",
            Schema = new OpenApiSchema { Type = JsonSchemaType.String, Format = "uuid" },
        });
    }
}
