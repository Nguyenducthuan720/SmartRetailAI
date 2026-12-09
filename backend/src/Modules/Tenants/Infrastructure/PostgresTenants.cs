using Dapper;
using SmartRetailAI.BuildingBlocks.Application;
using SmartRetailAI.BuildingBlocks.Domain;
using SmartRetailAI.BuildingBlocks.Infrastructure;
using SmartRetailAI.Modules.Tenants.Application;

namespace SmartRetailAI.Modules.Tenants.Infrastructure;

public sealed class PostgresTenants(RetailDb db) : ITenantQueries, ITenantWriter
{
    public Task<IEnumerable<TenantSummary>> List() =>
        db.Connection.QueryAsync<TenantSummary>("SELECT id, name FROM retail.my_tenants() ORDER BY name, id");

    public async Task<TenantDetail> GetById(Guid id) =>
        await db.Connection.QuerySingleOrDefaultAsync<TenantDetail>(
            """SELECT id, name, retail.is_owner(id) AS "isOwner" FROM retail.tenant WHERE id = @id""", new { id })
        ?? throw new ApplicationFailure(Failure.NotFound, "Không tìm thấy doanh nghiệp.");

    public async Task<TenantSummary> Create(string name)
    {
        var trimmed = name?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(trimmed))
            throw new BusinessRuleException("Tên doanh nghiệp không được để trống.");

        return await db.Connection.QuerySingleAsync<TenantSummary>(
            "SELECT id, name FROM retail.create_tenant(@trimmed)", new { trimmed });
    }

    private record MemberRow(Guid Subject, string Email, bool IsOwner, Guid? BranchId, bool CanSell, bool CanStock);

    public async Task<IEnumerable<TenantMember>> Members()
    {
        var rows = await db.Connection.QueryAsync<MemberRow>("""
            SELECT subject, email, is_owner AS "isOwner", branch_id AS "branchId",
                   can_sell AS "canSell", can_stock AS "canStock"
            FROM retail.team_roster() ORDER BY is_owner DESC, email, branch_id
            """);
        return rows.GroupBy(r => new {r.Subject, r.Email, r.IsOwner})
            .Select(g => new TenantMember(g.Key.Subject, g.Key.Email, g.Key.IsOwner,
                g.Where(r => r.BranchId.HasValue).Select(r => new BranchGrant(r.BranchId!.Value, r.CanSell, r.CanStock))));
    }

    public async Task SetAccess(string email, BranchGrant grant)
    {
        var result = await db.Connection.ExecuteScalarAsync<string>(
            "SELECT retail.set_staff_access(@login, @branchId, @canSell, @canStock)",
            new { login = email.Trim().Normalize().ToUpperInvariant(), grant.BranchId, grant.CanSell, grant.CanStock });
        switch (result)
        {
            case "ok": return;
            case "branch": throw new ApplicationFailure(Failure.NotFound, "Không tìm thấy chi nhánh trong doanh nghiệp.");
            case "account": throw new ApplicationFailure(Failure.NotFound, "Email này chưa có tài khoản SmartRetailAI.");
            case "owner": throw new ApplicationFailure(Failure.Conflict, "Chủ doanh nghiệp có toàn quyền tại mọi chi nhánh.");
            default: throw new InvalidOperationException("Không xác định được kết quả cấp quyền.");
        }
    }
}
