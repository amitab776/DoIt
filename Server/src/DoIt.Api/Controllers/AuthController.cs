using DoIt.Application.DTOs;
using DoIt.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace DoIt.Api.Controllers;

[Route("api/v1/auth")]
public sealed class AuthController(AuthService authService, IHostEnvironment env) : ApiControllerBase
{
    private const string RefreshCookieName = "doit_refresh";

    [HttpPost("register")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<ActionResult<AuthResponse>> Register([FromBody] RegisterRequest request, CancellationToken ct)
    {
        var result = await authService.RegisterAsync(request, ct);
        SetRefreshCookie(result.RefreshToken);
        return Ok(new AuthResponse(result.AccessToken, result.ExpiresInSeconds, result.User));
    }

    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<ActionResult<AuthResponse>> Login([FromBody] LoginRequest request, CancellationToken ct)
    {
        var result = await authService.LoginAsync(request, ct);
        SetRefreshCookie(result.RefreshToken);
        return Ok(new AuthResponse(result.AccessToken, result.ExpiresInSeconds, result.User));
    }

    [HttpPost("refresh")]
    [AllowAnonymous]
    public async Task<ActionResult<AuthResponse>> Refresh(CancellationToken ct)
    {
        var rawRefresh = Request.Cookies[RefreshCookieName] ?? string.Empty;
        var result = await authService.RefreshAsync(rawRefresh, ct);
        SetRefreshCookie(result.RefreshToken);
        return Ok(new AuthResponse(result.AccessToken, result.ExpiresInSeconds, result.User));
    }

    [HttpPost("logout")]
    [AllowAnonymous]
    public async Task<IActionResult> Logout(CancellationToken ct)
    {
        var rawRefresh = Request.Cookies[RefreshCookieName];
        await authService.LogoutAsync(rawRefresh, ct);
        Response.Cookies.Delete(RefreshCookieName, new CookieOptions { Path = "/api/v1/auth" });
        return NoContent();
    }

    [HttpGet("me")]
    [Authorize]
    public async Task<ActionResult<UserDto>> Me(CancellationToken ct) =>
        Ok(await authService.GetCurrentUserAsync(CurrentUserId, ct));

    [HttpPatch("me")]
    [Authorize]
    public async Task<ActionResult<UserDto>> UpdatePreferences([FromBody] UpdatePreferencesRequest request, CancellationToken ct) =>
        Ok(await authService.UpdatePreferencesAsync(CurrentUserId, request, ct));

    private void SetRefreshCookie(string refreshToken)
    {
        Response.Cookies.Append(RefreshCookieName, refreshToken, new CookieOptions
        {
            HttpOnly = true,
            Secure = !env.IsDevelopment(),
            SameSite = SameSiteMode.Lax,
            Path = "/api/v1/auth",
            Expires = DateTimeOffset.UtcNow.AddDays(30)
        });
    }
}
