using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.BearerToken;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Npgsql;
using SmartRetailAI.Modules.Identity.Infrastructure;

namespace SmartRetailAI.API.Controllers;

public record LoginRequest([EmailAddress, MaxLength(256)] string Email, string Password);
public record RegisterAccountRequest([EmailAddress, MaxLength(256)] string Email, string Password);
public record RefreshTokenRequest(string RefreshToken);

/// <summary>
/// Xác thực tài khoản và quản lý phiên Bearer Token.
/// </summary>
[ApiController]
[Route("api/v1/auth")]
[Produces("application/json")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AuthController(
    UserManager<IdentityUser<Guid>> users,
    SignInManager<IdentityUser<Guid>> signIn,
    RefreshSessions sessions,
    IOptionsMonitor<BearerTokenOptions> bearerOptions) : ControllerBase
{
    /// <summary>
    /// Đăng ký tài khoản mới bằng email và mật khẩu.
    /// </summary>
    [HttpPost("register"), EnableRateLimiting("login")]
    public async Task<IActionResult> Register(RegisterAccountRequest body)
    {
        var email = body.Email.Trim();
        var user = new IdentityUser<Guid> { Id = Guid.NewGuid(), UserName = email, Email = email };
        IdentityResult result;
        try { result = await users.CreateAsync(user, body.Password); }
        catch (DbUpdateException e) when (e.InnerException is PostgresException
               { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "UserNameIndex" })
        {
            return DuplicateEmail();
        }
        if (result.Errors.Any(error => error.Code is "DuplicateEmail" or "DuplicateUserName"))
            return DuplicateEmail();
        if (!result.Succeeded)
            return Problem(
                title: "Dữ liệu không hợp lệ",
                detail: "Email hoặc mật khẩu không đáp ứng yêu cầu: " + string.Join(", ", result.Errors.Select(e => e.Code)),
                statusCode: StatusCodes.Status400BadRequest);
        return StatusCode(StatusCodes.Status201Created, new { user.Id, user.Email });
    }

    /// <summary>
    /// Đăng nhập để nhận Access Token (Bearer, 15 phút) và Refresh Token.
    /// </summary>
    [HttpPost("login"), EnableRateLimiting("login")]
    public async Task<IActionResult> Login(LoginRequest body, CancellationToken ct)
    {
        var user = await users.FindByNameAsync(body.Email.Trim());
        if (user is null || !(await signIn.CheckPasswordSignInAsync(user, body.Password, lockoutOnFailure: true)).Succeeded
            || await users.GetTwoFactorEnabledAsync(user))
            return Problem(
                title: "Đăng nhập thất bại",
                detail: "Thông tin đăng nhập không hợp lệ hoặc tài khoản đang tạm khóa.",
                statusCode: StatusCodes.Status401Unauthorized);
        return Tokens(await sessions.Create(user.Id, await users.GetSecurityStampAsync(user), ct));
    }

    /// <summary>
    /// Đổi Refresh Token lấy cặp Access Token và Refresh Token mới.
    /// </summary>
    [HttpPost("refresh")]
    public async Task<IActionResult> Refresh(RefreshTokenRequest body, CancellationToken ct)
    {
        var session = await sessions.Rotate(body.RefreshToken, ct);
        return session is null
            ? Problem(
                title: "Phiên không hợp lệ",
                detail: "Phiên làm mới không hợp lệ hoặc đã hết hạn.",
                statusCode: StatusCodes.Status401Unauthorized)
            : Tokens(session);
    }

    /// <summary>
    /// Thu hồi phiên hiện tại (đăng xuất).
    /// </summary>
    [HttpPost("logout"), Authorize(AuthenticationSchemes = BearerTokenDefaults.AuthenticationScheme)]
    public async Task<IActionResult> Logout(CancellationToken ct)
    {
        if (!Guid.TryParse(User.FindFirstValue("sid"), out var id) ||
            !Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
            return Unauthorized();
        await sessions.Revoke(id, userId, ct);
        return NoContent();
    }

    private ObjectResult DuplicateEmail() => Problem(
        title: "Email đã tồn tại",
        detail: "Email đã được đăng ký.",
        statusCode: StatusCodes.Status409Conflict);

    private OkObjectResult Tokens(LoginSession session)
    {
        var options = bearerOptions.Get(BearerTokenDefaults.AuthenticationScheme);
        var identity = new ClaimsIdentity(BearerTokenDefaults.AuthenticationScheme);
        identity.AddClaim(new Claim(ClaimTypes.NameIdentifier, session.UserId.ToString()));
        identity.AddClaim(new Claim("sid", session.Id.ToString()));
        var now = DateTimeOffset.UtcNow;
        var ticket = new AuthenticationTicket(new ClaimsPrincipal(identity),
            new AuthenticationProperties { IssuedUtc = now, ExpiresUtc = now + options.BearerTokenExpiration },
            BearerTokenDefaults.AuthenticationScheme);
        return Ok(new
        {
            tokenType = "Bearer",
            accessToken = options.BearerTokenProtector.Protect(ticket),
            expiresIn = (int)options.BearerTokenExpiration.TotalSeconds,
            session.RefreshToken
        });
    }
}
