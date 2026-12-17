using HrManagement.Domain.Enums;

namespace HrManagement.Application.DTOs;

public sealed record LoginRequest(string Email, string Password);

public sealed record RefreshTokenRequest(string RefreshToken);

public sealed record LogoutRequest(string RefreshToken);

public sealed record ChangePasswordRequest(string CurrentPassword, string NewPassword);

public sealed record AuthResponse(
    string AccessToken,
    DateTime AccessTokenExpiresAtUtc,
    string RefreshToken,
    DateTime RefreshTokenExpiresAtUtc,
    UserInfoDto User);

public sealed record UserInfoDto(
    Guid UserId,
    string Email,
    Role Role,
    bool IsActive,
    Guid? EmployeeId,
    string? EmployeeCode,
    string? FullName);
