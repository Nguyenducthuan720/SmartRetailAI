using System.Threading.RateLimiting;
using Dapper;
using Microsoft.AspNetCore.Authentication.BearerToken;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using SmartRetailAI.BuildingBlocks.Application;
using SmartRetailAI.BuildingBlocks.Infrastructure;
using SmartRetailAI.Modules.Forecasting.Application;
using SmartRetailAI.Modules.Forecasting.Infrastructure;
using SmartRetailAI.Modules.Identity.Infrastructure;
using SmartRetailAI.Modules.Inventory.Application;
using SmartRetailAI.Modules.Inventory.Infrastructure;
using SmartRetailAI.Modules.Orders.Application;
using SmartRetailAI.Modules.Orders.Infrastructure;
using SmartRetailAI.Modules.Products.Application;
using SmartRetailAI.Modules.Products.Infrastructure;
using SmartRetailAI.Modules.Replenishment.Application;
using SmartRetailAI.Modules.Replenishment.Infrastructure;
using SmartRetailAI.Modules.Reporting.Application;
using SmartRetailAI.Modules.Reporting.Infrastructure;
using SmartRetailAI.Modules.Tenants.Application;
using SmartRetailAI.Modules.Tenants.Infrastructure;
using SmartRetailAI.Modules.Warehouses.Application;
using SmartRetailAI.Modules.Warehouses.Infrastructure;

namespace SmartRetailAI.API.Extensions;

internal static class RetailServices
{
    public static void AddRetailServices(this WebApplicationBuilder builder, bool setup)
    {
        var services = builder.Services;
        var connection = builder.Configuration.GetConnectionString(setup ? "Setup" : "Retail")
            ?? throw new InvalidOperationException(setup ? "Thiếu ConnectionStrings__Setup." : "Thiếu ConnectionStrings__Retail.");

        services.AddDbContext<AccountDb>(o => o.UseNpgsql(connection));
        services.AddIdentityCore<IdentityUser<Guid>>(o =>
        {
            o.Lockout.MaxFailedAccessAttempts = 5;
            o.User.RequireUniqueEmail = true;
        }).AddEntityFrameworkStores<AccountDb>().AddSignInManager();

        services.AddAuthentication(BearerTokenDefaults.AuthenticationScheme)
            .AddBearerToken(o => o.BearerTokenExpiration = TimeSpan.FromMinutes(15));

        services.AddScoped<RefreshSessions>();
        services.AddAuthorization();
        services.AddSingleton(_ => NpgsqlDataSource.Create(connection));

        services.AddRateLimiter(o =>
        {
            o.RejectionStatusCode = 429;
            o.AddPolicy("login", ctx => RateLimitPartition.GetFixedWindowLimiter(
                ctx.Connection.RemoteIpAddress?.ToString() ?? "local",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = 20, Window = TimeSpan.FromMinutes(1) }));
        });

        builder.WebHost.ConfigureKestrel(o => o.Limits.MaxRequestBodySize = 2_000_000);

        services.AddScoped<RetailDb>();
        services.AddScoped<IRequestTransaction>(sp => sp.GetRequiredService<RetailDb>());
        services.AddScoped<IOrderWriter, PostgresOrders>();
        services.AddScoped<IOrderQueries, PostgresOrders>();
        services.AddScoped<IStockWriter, PostgresInventory>();
        services.AddScoped<IStockQueries, PostgresInventory>();
        services.AddScoped<IProductQueries, PostgresProducts>();
        services.AddScoped<IProductWriter, PostgresProducts>();
        services.AddScoped<IRevenueQueries, PostgresReporting>();
        services.AddScoped<ITenantQueries, PostgresTenants>();
        services.AddScoped<ITenantWriter, PostgresTenants>();
        services.AddScoped<IBranchQueries, PostgresWarehouses>();
        services.AddScoped<IBranchWriter, PostgresWarehouses>();
        services.AddScoped<IForecastQueries, PostgresForecasting>();
        services.AddScoped<IReplenishmentQueries, PostgresReplenishment>();
        services.AddScoped<IReplenishmentWriter, PostgresReplenishment>();
        services.AddScoped<OrderCommands>();
        services.AddScoped<InventoryCommands>();
        services.AddScoped<ForecastCommands>();
        services.AddScoped<ReplenishmentCommands>();

        var aiBaseUrl = builder.Configuration["AiService:BaseUrl"] ?? "http://127.0.0.1:8000";
        services.AddHttpClient<HttpAiServiceClient>(client =>
        {
            client.BaseAddress = new Uri(aiBaseUrl);
            client.Timeout = TimeSpan.FromSeconds(60);
        });
        services.AddScoped<IAiForecastClient>(sp => sp.GetRequiredService<HttpAiServiceClient>());
        services.AddScoped<IAiReplenishmentClient>(sp => sp.GetRequiredService<HttpAiServiceClient>());

        services.AddProblemDetails();
        services.AddControllers().ConfigureApiBehaviorOptions(options =>
            options.InvalidModelStateResponseFactory = context =>
            {
                var errors = context.ModelState
                    .Where(entry => entry.Value?.Errors.Count > 0)
                    .ToDictionary(
                        entry => entry.Key,
                        entry => entry.Value!.Errors.Select(e => e.ErrorMessage).ToArray());

                return new BadRequestObjectResult(new ValidationProblemDetails(errors)
                {
                    Title = "Dữ liệu không hợp lệ",
                    Status = StatusCodes.Status400BadRequest,
                    Detail = "Dữ liệu yêu cầu chưa đầy đủ hoặc sai định dạng."
                });
            });
    }

    public static async Task CheckDatabaseRole(this WebApplication app)
    {
        await using var db = await app.Services.GetRequiredService<NpgsqlDataSource>().OpenConnectionAsync();
        if (await db.ExecuteScalarAsync<bool>("""
            SELECT r.rolsuper OR r.rolbypassrls OR pg_has_role(r.oid, c.relowner, 'USAGE')
            FROM pg_roles r, pg_class c WHERE r.rolname = current_user AND c.oid = 'retail.sales_order'::regclass
            """))
            throw new InvalidOperationException("Chạy API bằng tài khoản ứng dụng có giới hạn quyền.");
    }
}
