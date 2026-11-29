using DoIt.Application.Abstractions;
using DoIt.Application.DTOs;
using DoIt.Domain.Entities;
using DoIt.Domain.Exceptions;
using DoIt.Domain.Time;

namespace DoIt.Application.Services;

public sealed class AuthOptions
{
    public bool AllowRegistration { get; set; }
    public bool AllowInitialSetup { get; set; } = true;
}

public sealed class AuthService(
    IUserRepository users,
    IProjectRepository projects,
    IRefreshTokenRepository refreshTokens,
    IUnitOfWork unitOfWork,
    IPasswordHasherService passwordHasher,
    ITokenService tokenService,
    TimeProvider timeProvider,
    AuthOptions authOptions)
{
    public async Task<AuthResult> RegisterAsync(RegisterRequest request, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrWhiteSpace(request.Password) || request.Password.Length < 8)
            throw new ValidationDomainException("Valid email and a password of at least 8 characters are required.");

        var anyUsers = await users.AnyUsersAsync(ct);
        if (anyUsers && !authOptions.AllowRegistration)
            throw new UnauthorizedDomainException("Registration is closed for this instance.");
        if (!anyUsers && !authOptions.AllowInitialSetup && !authOptions.AllowRegistration)
            throw new UnauthorizedDomainException("Registration is closed for this instance.");

        var normalizedEmail = request.Email.Trim().ToLowerInvariant();
        if (await users.GetByEmailAsync(normalizedEmail, ct) is not null)
            throw new ConflictException("An account with this email already exists.");

        var tz = TimeZoneHelper.ResolveTimeZone(request.DefaultTimeZone ?? "UTC").Id;
        var now = timeProvider.GetUtcNow();
        var user = new User(
            Guid.NewGuid(),
            normalizedEmail,
            string.Empty,
            string.IsNullOrWhiteSpace(request.DisplayName) ? normalizedEmail.Split('@')[0] : request.DisplayName,
            tz,
            now);

        var hash = passwordHasher.HashPassword(user, request.Password);
        user = new User(user.Id, user.Email, hash, user.DisplayName, user.DefaultTimeZone, now);

        var inbox = new Project(Guid.NewGuid(), user.Id, "Inbox", "#4F6D7A", isInbox: true, sortOrder: 0);

        return await unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            await users.AddAsync(user, token);
            await projects.AddAsync(inbox, token);
            return await IssueSessionAsync(user, token);
        }, ct);
    }

    public async Task<AuthResult> LoginAsync(LoginRequest request, CancellationToken ct = default)
    {
        var normalizedEmail = (request.Email ?? string.Empty).Trim().ToLowerInvariant();
        var user = await users.GetByEmailAsync(normalizedEmail, ct);
        if (user is null || !passwordHasher.VerifyPassword(user, request.Password ?? string.Empty))
        {
            throw new UnauthorizedDomainException("Invalid email or password.");
        }

        return await unitOfWork.ExecuteInTransactionAsync(
            token => IssueSessionAsync(user, token),
            ct);
    }

    public async Task<AuthResult> RefreshAsync(string rawRefreshToken, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(rawRefreshToken))
            throw new UnauthorizedDomainException("Missing refresh token.");

        var now = timeProvider.GetUtcNow();
        var hash = tokenService.HashRefreshToken(rawRefreshToken);
        var existing = await refreshTokens.GetByHashAsync(hash, ct);

        if (existing is null || !existing.IsActive(now))
        {
            if (existing is not null)
            {
                await refreshTokens.RevokeAllForUserAsync(existing.UserId, now, ct);
                await unitOfWork.SaveChangesAsync(ct);
            }
            throw new UnauthorizedDomainException("Invalid or expired refresh token.");
        }

        var user = await users.GetByIdAsync(existing.UserId, ct)
            ?? throw new UnauthorizedDomainException("Account no longer exists.");

        return await unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            var nextRaw = tokenService.GenerateRefreshToken();
            var nextHash = tokenService.HashRefreshToken(nextRaw);
            existing.Revoke(now, nextHash);

            var nextEntity = new RefreshToken(
                Guid.NewGuid(),
                user.Id,
                nextHash,
                now.AddDays(tokenService.RefreshTokenExpiryDays),
                now);
            await refreshTokens.AddAsync(nextEntity, token);

            var accessToken = tokenService.CreateAccessToken(user);
            return new AuthResult(accessToken, tokenService.AccessTokenExpirySeconds, nextRaw, ToUserDto(user));
        }, ct);
    }

    public async Task LogoutAsync(string? rawRefreshToken, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(rawRefreshToken)) return;

        var hash = tokenService.HashRefreshToken(rawRefreshToken);
        var existing = await refreshTokens.GetByHashAsync(hash, ct);
        if (existing is not null && existing.RevokedAtUtc is null)
        {
            existing.Revoke(timeProvider.GetUtcNow());
            await unitOfWork.SaveChangesAsync(ct);
        }
    }

    public async Task<UserDto> GetCurrentUserAsync(Guid userId, CancellationToken ct = default)
    {
        var user = await users.GetByIdAsync(userId, ct)
            ?? throw new NotFoundException("User not found.");
        return ToUserDto(user);
    }

    public async Task<UserDto> UpdatePreferencesAsync(Guid userId, UpdatePreferencesRequest request, CancellationToken ct = default)
    {
        var user = await users.GetByIdAsync(userId, ct)
            ?? throw new NotFoundException("User not found.");

        string? resolvedTz = null;
        if (!string.IsNullOrWhiteSpace(request.DefaultTimeZone))
        {
            resolvedTz = TimeZoneHelper.ResolveTimeZone(request.DefaultTimeZone).Id;
        }

        user.UpdatePreferences(request.DisplayName, resolvedTz);
        await unitOfWork.SaveChangesAsync(ct);
        return ToUserDto(user);
    }

    private async Task<AuthResult> IssueSessionAsync(User user, CancellationToken ct)
    {
        var now = timeProvider.GetUtcNow();
        var rawRefresh = tokenService.GenerateRefreshToken();
        var refreshEntity = new RefreshToken(
            Guid.NewGuid(),
            user.Id,
            tokenService.HashRefreshToken(rawRefresh),
            now.AddDays(tokenService.RefreshTokenExpiryDays),
            now);

        await refreshTokens.AddAsync(refreshEntity, ct);
        var accessToken = tokenService.CreateAccessToken(user);
        return new AuthResult(accessToken, tokenService.AccessTokenExpirySeconds, rawRefresh, ToUserDto(user));
    }

    private static UserDto ToUserDto(User user) =>
        new(user.Id, user.Email, user.DisplayName, user.DefaultTimeZone);
}
