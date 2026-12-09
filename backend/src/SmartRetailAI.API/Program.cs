using SmartRetailAI.API.Configuration;
using SmartRetailAI.API.Extensions;
using SmartRetailAI.API.Middlewares;

var setup = args is ["setup-db"];
var builder = WebApplication.CreateBuilder(setup ? [] : args);
builder.AddRetailServices(setup);
builder.Services.AddRetailOpenApi();

var app = builder.Build();
if (setup)
{
    await DatabaseBootstrap.Run(app.Services, app.Configuration);
    return;
}

await app.CheckDatabaseRole();

if (!app.Environment.IsProduction() || builder.Configuration.GetValue("Retail:OpenApi", false))
{
    app.UseSwagger();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint(
            $"/swagger/{OpenApiConfiguration.DocumentName}/swagger.json",
            "SmartRetailAI REST API v1");
        options.DisplayRequestDuration();
        options.EnablePersistAuthorization();
    });
}

app.UseMiddleware<RetailMiddleware>();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.Run();
