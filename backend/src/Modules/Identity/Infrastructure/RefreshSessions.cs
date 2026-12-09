using System.Security.Cryptography;
using Dapper;
using Microsoft.AspNetCore.WebUtilities;
using Npgsql;

namespace SmartRetailAI.Modules.Identity.Infrastructure;

public sealed record LoginSession(Guid Id, Guid UserId, string RefreshToken);

public sealed class RefreshSessions(NpgsqlDataSource data)
{
    public async Task<LoginSession> Create(Guid userId, string securityStamp, CancellationToken ct)
    {
        var id = Guid.NewGuid();
        var secret = RandomNumberGenerator.GetBytes(32);
        await using var db = await data.OpenConnectionAsync(ct);
        await using var tx = await db.BeginTransactionAsync(ct);
        await db.ExecuteAsync(new CommandDefinition("""
            DELETE FROM retail_identity.refresh_session WHERE user_id=@userId AND expires_at <= now();
            INSERT INTO retail_identity.refresh_session (id,user_id,token_hash,security_stamp,expires_at)
            VALUES (@id,@userId,@hash,@securityStamp,now() + interval '7 days');
            """, new { id, userId, hash = SHA256.HashData(secret), securityStamp }, tx, cancellationToken: ct));
        await tx.CommitAsync(ct);
        return new(id, userId, WebEncoders.Base64UrlEncode(secret));
    }

    public async Task<LoginSession?> Rotate(string token, CancellationToken ct)
    {
        if (token.Length != 43) return null;
        byte[] oldSecret;
        try { oldSecret = WebEncoders.Base64UrlDecode(token); }
        catch (FormatException) { return null; }
        if (WebEncoders.Base64UrlEncode(oldSecret) != token) return null;

        var secret = RandomNumberGenerator.GetBytes(32);
        await using var db = await data.OpenConnectionAsync(ct);
        var session = await db.QuerySingleOrDefaultAsync<SessionOwner>(new CommandDefinition("""
            UPDATE retail_identity.refresh_session AS s SET token_hash=@hash
            FROM retail_identity."AspNetUsers" AS u
            WHERE s.token_hash=@oldHash AND s.expires_at > now() AND s.user_id=u."Id"
              AND s.security_stamp=u."SecurityStamp"
              AND (NOT u."LockoutEnabled" OR u."LockoutEnd" IS NULL OR u."LockoutEnd" <= now())
            RETURNING s.id AS "Id", s.user_id AS "UserId"
            """, new { hash = SHA256.HashData(secret), oldHash = SHA256.HashData(oldSecret) }, cancellationToken: ct));
        return session is null ? null : new(session.Id, session.UserId, WebEncoders.Base64UrlEncode(secret));
    }

    public async Task Revoke(Guid id, Guid userId, CancellationToken ct)
    {
        await using var db = await data.OpenConnectionAsync(ct);
        await db.ExecuteAsync(new CommandDefinition(
            "DELETE FROM retail_identity.refresh_session WHERE id=@id AND user_id=@userId",
            new { id, userId }, cancellationToken: ct));
    }

    private sealed record SessionOwner(Guid Id, Guid UserId);
}
