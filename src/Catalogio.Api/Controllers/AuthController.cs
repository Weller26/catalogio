using System.Net.Mail;
using System.Security.Claims;
using System.Text;
using Catalogio.Api.Authentication;
using Catalogio.Api.Observability;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.JsonWebTokens;

namespace Catalogio.Api.Controllers;

[ApiController]
[Route("api/v1")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AuthController(AuthService auth, IWebHostEnvironment environment, CatalogioMetrics metrics) : ControllerBase
{
    private const string RefreshCookieName = "catalogio_refresh_token";
    private const int CredentialsBodyLimit = 1024 * 1024;
    private const int MaxEmailBytes = 254;
    private const int MaxPasswordBytes = 72;

    [AllowAnonymous]
    [HttpPost("auth/register")]
    [RequestSizeLimit(CredentialsBodyLimit)]
    public async Task<ActionResult<UserResponse>> Register(Credentials request, CancellationToken cancellationToken)
    {
        var email = NormalizeEmail(request.Email);
        if (email.Contains('\0') || Encoding.UTF8.GetByteCount(email) > MaxEmailBytes ||
            !MailAddress.TryCreate(email, out var address) || address.Address != email)
        {
            return BadRequest(new ApiError("invalid email"));
        }

        var password = request.Password ?? string.Empty;
        var passwordBytes = Encoding.UTF8.GetByteCount(password);
        if (passwordBytes < 8)
        {
            return BadRequest(new ApiError("password must contain at least 8 bytes"));
        }

        if (passwordBytes > MaxPasswordBytes)
        {
            return BadRequest(new ApiError("password must not exceed 72 bytes"));
        }

        var user = await auth.RegisterAsync(email, password, cancellationToken);
        if (user is null)
        {
            return Conflict(new ApiError("email already exists"));
        }

        metrics.RecordRegistration();
        return StatusCode(StatusCodes.Status201Created, user);
    }

    [AllowAnonymous]
    [HttpPost("auth/login")]
    [RequestSizeLimit(CredentialsBodyLimit)]
    public async Task<ActionResult<LoginResponse>> Login(Credentials request, CancellationToken cancellationToken)
    {
        var email = NormalizeEmail(request.Email);
        var password = request.Password;
        if (email.Length == 0 || email.Contains('\0') || Encoding.UTF8.GetByteCount(email) > MaxEmailBytes ||
            string.IsNullOrEmpty(password) || Encoding.UTF8.GetByteCount(password) > MaxPasswordBytes)
        {
            metrics.RecordLogin(success: false);
            return Unauthorized(new ApiError("login failed: invalid credentials"));
        }

        var session = await auth.LoginAsync(email, password, cancellationToken);
        metrics.RecordLogin(session is not null);
        if (session is not { } login)
        {
            return Unauthorized(new ApiError("login failed: invalid credentials"));
        }

        Response.Cookies.Append(RefreshCookieName, login.RefreshToken, RefreshCookieOptions(AuthService.RefreshTokenLifetime));
        return Ok(login.Response);
    }

    [AllowAnonymous]
    [HttpPost("auth/refresh")]
    public async Task<ActionResult<RefreshResponse>> Refresh(CancellationToken cancellationToken)
    {
        if (!Request.Cookies.TryGetValue(RefreshCookieName, out var refreshToken))
        {
            return Unauthorized(new ApiError("refresh token required"));
        }

        var accessToken = string.IsNullOrEmpty(refreshToken) ? null : await auth.RefreshAsync(refreshToken, cancellationToken);
        return accessToken is null
            ? Unauthorized(new ApiError("invalid refresh token"))
            : Ok(new RefreshResponse(accessToken));
    }

    [AllowAnonymous]
    [HttpPost("auth/logout")]
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        if (Request.Cookies.TryGetValue(RefreshCookieName, out var refreshToken) && !string.IsNullOrEmpty(refreshToken))
        {
            await auth.RevokeAsync(refreshToken, cancellationToken);
        }

        var expiredCookie = RefreshCookieOptions(TimeSpan.Zero);
        expiredCookie.Expires = DateTimeOffset.UnixEpoch;
        Response.Cookies.Append(RefreshCookieName, string.Empty, expiredCookie);
        return Ok(new { message = "logged out" });
    }

    [Authorize]
    [HttpGet("me")]
    public async Task<ActionResult<UserResponse>> Me(CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(User.FindFirstValue(JwtRegisteredClaimNames.Sub), out var userId))
        {
            return Challenge();
        }

        var user = await auth.GetUserAsync(userId, cancellationToken);
        if (user is null)
        {
            return Challenge();
        }

        return Ok(user);
    }

    private CookieOptions RefreshCookieOptions(TimeSpan maxAge) => new()
    {
        HttpOnly = true,
        Secure = Request.IsHttps || !environment.IsDevelopment(),
        SameSite = SameSiteMode.Lax,
        Path = "/",
        MaxAge = maxAge
    };

    private static string NormalizeEmail(string? email) => email?.Trim().ToLowerInvariant() ?? string.Empty;
}
