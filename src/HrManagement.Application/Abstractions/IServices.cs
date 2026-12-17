using HrManagement.Application.DTOs;
using HrManagement.Domain.Entities;
using HrManagement.Domain.Enums;

namespace HrManagement.Application.Abstractions;

public interface ICurrentUserService
{
    Guid? UserId { get; }
    Guid? EmployeeId { get; }
    string? Email { get; }
    Role? Role { get; }
    bool IsAuthenticated { get; }
}

public interface IPasswordHasher
{
    string Hash(string password);
    bool Verify(string password, string passwordHash);
}

public interface IJwtTokenService
{
    string GenerateAccessToken(UserAccount user);
    string GenerateRefreshToken();
    string HashToken(string token);
    int AccessTokenMinutes { get; }
    int RefreshTokenDays { get; }
}

public interface INotificationDispatcher
{
    Task SendAsync(
        Guid userAccountId,
        string title,
        string message,
        string type = "Info",
        string? referenceId = null,
        CancellationToken ct = default);
}

public interface IPayslipPdfGenerator
{
    byte[] Generate(Payslip payslip);
}

public interface IAttendanceExcelExporter
{
    byte[] ExportMonthlyAttendance(
        int year,
        int month,
        IReadOnlyList<MonthlyAttendanceSummaryDto> summary,
        IReadOnlyList<AttendanceRecordDto> dailyDetails);
}
