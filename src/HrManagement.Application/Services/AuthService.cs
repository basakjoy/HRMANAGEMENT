using HrManagement.Application.Abstractions;
using HrManagement.Application.Common;
using HrManagement.Application.DTOs;
using HrManagement.Domain.Abstractions;
using HrManagement.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace HrManagement.Application.Services;

public sealed class AuthService(
    IAppDbContext db,
    IPasswordHasher passwordHasher,
    IJwtTokenService jwtService,
    IClock clock)
{
    private const int MaxFailedAttempts = 5;
    private static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(15);

    public async Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken ct = default)
    {
        var normalizedEmail = request.Email.Trim().ToLowerInvariant();
        var user = await db.UserAccounts
            .Include(u => u.Employee)
            .FirstOrDefaultAsync(u => u.Email.ToLower() == normalizedEmail, ct);

        if (user is null)
            throw new UnauthorizedException("Invalid email or password.");

        if (!user.IsActive)
            throw new UnauthorizedException("Account is deactivated.");

        if (user.LockoutEndUtc.HasValue && user.LockoutEndUtc.Value > clock.UtcNow)
            throw new UnauthorizedException($"Account is locked until {user.LockoutEndUtc.Value:O}.");

        if (!passwordHasher.Verify(request.Password, user.PasswordHash))
        {
            user.FailedLoginAttempts++;
            if (user.FailedLoginAttempts >= MaxFailedAttempts)
            {
                user.LockoutEndUtc = clock.UtcNow.Add(LockoutDuration);
            }
            await db.SaveChangesAsync(ct);
            throw new UnauthorizedException("Invalid email or password.");
        }

        user.FailedLoginAttempts = 0;
        user.LockoutEndUtc = null;

        var accessToken = jwtService.GenerateAccessToken(user);
        var refreshTokenRaw = jwtService.GenerateRefreshToken();
        var refreshTokenHash = jwtService.HashToken(refreshTokenRaw);
        var refreshExpires = clock.UtcNow.AddDays(jwtService.RefreshTokenDays);

        db.RefreshTokens.Add(new RefreshToken
        {
            UserAccountId = user.Id,
            TokenHash = refreshTokenHash,
            ExpiresAtUtc = refreshExpires
        });

        await db.SaveChangesAsync(ct);

        return new AuthResponse(
            AccessToken: accessToken,
            AccessTokenExpiresAtUtc: clock.UtcNow.AddMinutes(jwtService.AccessTokenMinutes),
            RefreshToken: refreshTokenRaw,
            RefreshTokenExpiresAtUtc: refreshExpires,
            User: MapUserInfo(user));
    }

    public async Task<AuthResponse> RefreshAsync(RefreshTokenRequest request, CancellationToken ct = default)
    {
        var tokenHash = jwtService.HashToken(request.RefreshToken);
        var existingToken = await db.RefreshTokens
            .Include(rt => rt.UserAccount)
            .ThenInclude(u => u.Employee)
            .FirstOrDefaultAsync(rt => rt.TokenHash == tokenHash, ct);

        if (existingToken is null)
            throw new UnauthorizedException("Invalid refresh token.");

        if (existingToken.IsRevoked)
        {
            // Reuse detected: revoke all active refresh tokens for this user
            var activeTokens = await db.RefreshTokens
                .Where(rt => rt.UserAccountId == existingToken.UserAccountId && rt.RevokedAtUtc == null)
                .ToListAsync(ct);

            foreach (var active in activeTokens)
            {
                active.RevokedAtUtc = clock.UtcNow;
            }

            await db.SaveChangesAsync(ct);
            throw new UnauthorizedException("Refresh token reuse detected. All sessions have been revoked.");
        }

        if (existingToken.ExpiresAtUtc <= clock.UtcNow)
            throw new UnauthorizedException("Refresh token has expired.");

        if (!existingToken.UserAccount.IsActive)
            throw new UnauthorizedException("Account is deactivated.");

        var newRefreshRaw = jwtService.GenerateRefreshToken();
        var newRefreshHash = jwtService.HashToken(newRefreshRaw);
        var newRefreshExpires = clock.UtcNow.AddDays(jwtService.RefreshTokenDays);

        existingToken.RevokedAtUtc = clock.UtcNow;
        existingToken.ReplacedByTokenHash = newRefreshHash;

        db.RefreshTokens.Add(new RefreshToken
        {
            UserAccountId = existingToken.UserAccountId,
            TokenHash = newRefreshHash,
            ExpiresAtUtc = newRefreshExpires
        });

        var accessToken = jwtService.GenerateAccessToken(existingToken.UserAccount);
        await db.SaveChangesAsync(ct);

        return new AuthResponse(
            AccessToken: accessToken,
            AccessTokenExpiresAtUtc: clock.UtcNow.AddMinutes(jwtService.AccessTokenMinutes),
            RefreshToken: newRefreshRaw,
            RefreshTokenExpiresAtUtc: newRefreshExpires,
            User: MapUserInfo(existingToken.UserAccount));
    }

    public async Task LogoutAsync(LogoutRequest request, CancellationToken ct = default)
    {
        var tokenHash = jwtService.HashToken(request.RefreshToken);
        var token = await db.RefreshTokens.FirstOrDefaultAsync(rt => rt.TokenHash == tokenHash, ct);
        if (token is not null && !token.IsRevoked)
        {
            token.RevokedAtUtc = clock.UtcNow;
            await db.SaveChangesAsync(ct);
        }
    }

    public async Task ChangePasswordAsync(Guid userId, ChangePasswordRequest request, CancellationToken ct = default)
    {
        var user = await db.UserAccounts.FirstOrDefaultAsync(u => u.Id == userId, ct)
            ?? throw new NotFoundException("User account not found.");

        if (!passwordHasher.Verify(request.CurrentPassword, user.PasswordHash))
            throw new BadRequestException("Current password is incorrect.");

        user.PasswordHash = passwordHasher.Hash(request.NewPassword);

        var activeTokens = await db.RefreshTokens
            .Where(rt => rt.UserAccountId == userId && rt.RevokedAtUtc == null)
            .ToListAsync(ct);

        foreach (var rt in activeTokens)
            rt.RevokedAtUtc = clock.UtcNow;

        await db.SaveChangesAsync(ct);
    }

    public async Task<UserInfoDto> GetMeAsync(Guid userId, CancellationToken ct = default)
    {
        var user = await db.UserAccounts
            .AsNoTracking()
            .Include(u => u.Employee)
            .FirstOrDefaultAsync(u => u.Id == userId, ct)
            ?? throw new NotFoundException("User account not found.");

        return MapUserInfo(user);
    }

    private static UserInfoDto MapUserInfo(UserAccount user) => new(
        UserId: user.Id,
        Email: user.Email,
        Role: user.Role,
        IsActive: user.IsActive,
        EmployeeId: user.EmployeeId,
        EmployeeCode: user.Employee?.EmployeeCode,
        FullName: user.Employee?.FullName);
}
