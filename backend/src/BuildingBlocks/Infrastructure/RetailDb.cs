using Dapper;
using Npgsql;
using SmartRetailAI.BuildingBlocks.Application;

namespace SmartRetailAI.BuildingBlocks.Infrastructure;

public sealed class RetailDb(NpgsqlDataSource data) : IRequestTransaction
{
    private NpgsqlConnection? current;
    public NpgsqlConnection Connection => current ?? throw new InvalidOperationException("Missing request transaction.");

    public async Task<T> Run<T>(Guid subject, Guid? tenantId, Guid? branchId, string permission,
        Func<Task<T>> operation, CancellationToken cancellation)
    {
        await using var c = await data.OpenConnectionAsync(cancellation);
        await using var tx = await c.BeginTransactionAsync(cancellation);
        await c.ExecuteAsync("SELECT set_config('retail.subject', @actor, true), set_config('retail.tenant_id', @tenant, true)",
            new { actor = subject.ToString(), tenant = tenantId?.ToString() ?? "" });
        if (tenantId.HasValue && !await c.ExecuteScalarAsync<bool>("SELECT retail.is_member(@tenantId)", new { tenantId }))
            throw new ApplicationFailure(Failure.NotFound, "Không tìm thấy doanh nghiệp.");
        if (permission == "owner" && !await c.ExecuteScalarAsync<bool>("SELECT retail.is_owner(@tenantId)", new { tenantId }))
            throw new ApplicationFailure(Failure.Forbidden, "Chỉ chủ doanh nghiệp được quản lý nhân viên.");
        if (branchId.HasValue)
        {
            if (!await c.ExecuteScalarAsync<bool>("SELECT EXISTS(SELECT FROM retail.branch WHERE id=@branchId)", new { branchId }))
                throw new ApplicationFailure(Failure.NotFound, "Không tìm thấy chi nhánh.");
            if (!await c.ExecuteScalarAsync<bool>("SELECT retail.branch_allowed(@tenantId,@branchId,@permission)", new { tenantId, branchId, permission }))
                throw new ApplicationFailure(Failure.Forbidden, "Bạn chưa được cấp quyền thao tác tại chi nhánh này.");
        }
        current = c;
        try
        {
            var result = await operation();
            await tx.CommitAsync(cancellation);
            return result;
        }
        finally { current = null; }
    }
}
