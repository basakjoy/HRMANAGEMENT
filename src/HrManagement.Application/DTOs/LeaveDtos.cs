using HrManagement.Domain.Enums;

namespace HrManagement.Application.DTOs;

public sealed record LeaveTypeDto(
    Guid Id,
    string Name,
    string Code,
    int AnnualEntitlementDays,
    bool IsPaid,
    int CarryForwardLimit,
    bool IsActive);

public sealed record CreateLeaveTypeRequest(
    string Name,
    string Code,
    int AnnualEntitlementDays,
    bool IsPaid,
    int CarryForwardLimit);

public sealed record LeaveBalanceDto(
    Guid Id,
    Guid EmployeeId,
    Guid LeaveTypeId,
    string LeaveTypeName,
    string LeaveTypeCode,
    bool IsPaid,
    int Year,
    decimal EntitledDays,
    decimal CarriedForwardDays,
    decimal UsedDays,
    decimal RemainingDays);

public sealed record CreateLeaveRequestDto(
    Guid LeaveTypeId,
    DateOnly StartDate,
    DateOnly EndDate,
    bool IsHalfDay,
    string Reason);

public sealed record ReviewLeaveRequestDto(bool Approve, string? ReviewNotes);

public sealed record LeaveRequestDto(
    Guid Id,
    Guid EmployeeId,
    string EmployeeCode,
    string EmployeeName,
    Guid LeaveTypeId,
    string LeaveTypeName,
    DateOnly StartDate,
    DateOnly EndDate,
    bool IsHalfDay,
    decimal TotalDays,
    string Reason,
    LeaveStatus Status,
    Guid? ReviewedByEmployeeId,
    string? ReviewedByName,
    DateTime? ReviewedAtUtc,
    string? ReviewNotes,
    DateTime CreatedAtUtc);

public sealed record TeamLeaveCalendarItemDto(
    Guid LeaveRequestId,
    Guid EmployeeId,
    string EmployeeName,
    string LeaveTypeName,
    DateOnly StartDate,
    DateOnly EndDate,
    bool IsHalfDay,
    decimal TotalDays);
