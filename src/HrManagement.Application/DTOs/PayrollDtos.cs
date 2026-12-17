using HrManagement.Domain.Enums;

namespace HrManagement.Application.DTOs;

public sealed record GeneratePayrollRequest(int Year, int Month);

public sealed record PayrollRunDto(
    Guid Id,
    int Year,
    int Month,
    PayrollRunStatus Status,
    DateTime GeneratedAtUtc,
    DateTime? FinalizedAtUtc,
    int PayslipCount,
    decimal TotalNetPay);

public sealed record PayslipDto(
    Guid Id,
    Guid PayrollRunId,
    Guid EmployeeId,
    string EmployeeCode,
    string EmployeeName,
    string DepartmentName,
    string Designation,
    int Year,
    int Month,
    PayrollRunStatus RunStatus,
    int TotalWorkingDays,
    int WorkedDays,
    int AbsentDays,
    decimal UnpaidLeaveDays,
    int LateArrivals,
    int LatePenaltyDays,
    decimal OvertimeHours,
    decimal BaseSalary,
    decimal Allowances,
    decimal ProRatedBase,
    decimal ProRatedAllowances,
    decimal OvertimePay,
    decimal GrossPay,
    decimal AbsentDeduction,
    decimal UnpaidLeaveDeduction,
    decimal LateDeduction,
    decimal TotalDeductions,
    decimal NetPay);
