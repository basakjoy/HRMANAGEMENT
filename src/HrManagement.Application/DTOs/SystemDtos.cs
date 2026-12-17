namespace HrManagement.Application.DTOs;

public sealed record NotificationDto(
    Guid Id,
    string Title,
    string Message,
    string Type,
    bool IsRead,
    DateTime? ReadAtUtc,
    string? ReferenceId,
    DateTime CreatedAtUtc);

public sealed record UnreadCountDto(int Count);

public sealed record AuditLogDto(
    Guid Id,
    Guid? UserAccountId,
    string? UserEmail,
    string EntityName,
    string EntityId,
    string Action,
    string? OldValuesJson,
    string? NewValuesJson,
    DateTime TimestampUtc);

public sealed record DailyAttendanceTrendItem(
    DateOnly Date,
    int Present,
    int Late,
    int Absent,
    int OnLeave);

public sealed record DepartmentBreakdownItem(
    Guid DepartmentId,
    string DepartmentName,
    int Headcount,
    int CheckedInToday,
    int LateToday,
    int OnLeaveToday);

public sealed record DashboardReportDto(
    DateOnly Date,
    int Headcount,
    int CheckedInToday,
    int LateToday,
    int OnLeaveToday,
    int NotYetCheckedInToday,
    int PendingLeaveApprovals,
    int PendingCorrectionApprovals,
    IReadOnlyList<DailyAttendanceTrendItem> SevenDayTrend,
    IReadOnlyList<DepartmentBreakdownItem> DepartmentBreakdown);

public sealed record MonthlyAttendanceSummaryDto(
    Guid EmployeeId,
    string EmployeeCode,
    string EmployeeName,
    string DepartmentName,
    int TotalWorkingDays,
    int WorkedDays,
    int AbsentDays,
    decimal PaidLeaveDays,
    decimal UnpaidLeaveDays,
    int LateArrivals,
    int TotalOvertimeMinutes);
