using HrManagement.Domain.Enums;

namespace HrManagement.Application.DTOs;

public sealed record CheckInRequest(double? Latitude, double? Longitude, string? Notes);
public sealed record CheckOutRequest(double? Latitude, double? Longitude, string? Notes);

public sealed record AttendanceRecordDto(
    Guid Id,
    Guid EmployeeId,
    string EmployeeCode,
    string EmployeeName,
    DateOnly Date,
    DateTime? CheckInUtc,
    DateTime? CheckOutUtc,
    AttendanceStatus Status,
    bool IsLate,
    int LateMinutes,
    int EarlyLeaveMinutes,
    int OvertimeMinutes,
    int WorkedMinutes,
    bool IsMissingCheckout,
    bool IsManualEntry,
    string? Notes);

public sealed record ManualAttendanceRequest(
    Guid EmployeeId,
    DateOnly Date,
    DateTime? CheckInUtc,
    DateTime? CheckOutUtc,
    AttendanceStatus Status,
    string? Notes);

public sealed record RequestCorrectionDto(
    Guid AttendanceRecordId,
    DateTime? RequestedCheckInUtc,
    DateTime? RequestedCheckOutUtc,
    string Reason);

public sealed record ReviewCorrectionDto(bool Approve, string? ReviewNotes);

public sealed record AttendanceCorrectionDto(
    Guid Id,
    Guid AttendanceRecordId,
    Guid EmployeeId,
    string EmployeeName,
    DateOnly AttendanceDate,
    DateTime? RequestedCheckInUtc,
    DateTime? RequestedCheckOutUtc,
    string Reason,
    CorrectionStatus Status,
    Guid? ReviewedByEmployeeId,
    string? ReviewedByName,
    DateTime? ReviewedAtUtc,
    string? ReviewNotes,
    DateTime CreatedAtUtc);
