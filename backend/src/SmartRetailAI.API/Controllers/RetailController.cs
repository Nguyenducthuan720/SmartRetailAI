using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.BearerToken;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartRetailAI.BuildingBlocks.Application;
using SmartRetailAI.BuildingBlocks.Domain;

namespace SmartRetailAI.API.Controllers;

/// <summary>
/// Marks a controller or action as requiring the X-Tenant-Id header so Swagger UI
/// displays it as a required header parameter.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class RequireTenantHeaderAttribute : Attribute;

[ApiController]
[Authorize(AuthenticationSchemes = BearerTokenDefaults.AuthenticationScheme)]
[Produces("application/json")]
public abstract class RetailController(IRequestTransaction transaction) : ControllerBase
{
    public const string TenantHeaderName = "X-Tenant-Id";

    protected Guid RequireTenantId()
    {
        if (!Request.Headers.TryGetValue(TenantHeaderName, out var raw) ||
            !Guid.TryParse(raw.FirstOrDefault(), out var tenantId) ||
            tenantId == Guid.Empty)
        {
            throw new BusinessRuleException($"Thiếu hoặc sai định dạng header {TenantHeaderName} (UUID).");
        }
        return tenantId;
    }

    protected Task<IActionResult> Run(Guid? tenantId, Guid? branchId, string permission, Func<Task<IActionResult>> action)
    {
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var subject))
            return Task.FromResult<IActionResult>(Unauthorized());
        return transaction.Run(subject, tenantId, branchId, permission, action, HttpContext.RequestAborted);
    }

    protected Task<IActionResult> AtTenant(string permission, Func<Guid, Task<IActionResult>> action)
    {
        var tenantId = RequireTenantId();
        return Run(tenantId, null, permission, () => action(tenantId));
    }

    protected Task<IActionResult> AtBranch(Guid branchId, string permission, Func<BranchScope, Task<IActionResult>> action)
    {
        if (branchId == Guid.Empty)
            throw new BusinessRuleException("Thiếu hoặc sai định dạng branchId (UUID).");
        var scope = new BranchScope(RequireTenantId(), branchId);
        return Run(scope.TenantId, scope.BranchId, permission, () => action(scope));
    }
}
