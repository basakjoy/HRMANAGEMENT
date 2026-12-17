using HrManagement.Application.Abstractions;
using HrManagement.Application.Common;
using HrManagement.Application.DTOs;
using HrManagement.Domain.Abstractions;
using HrManagement.Domain.Calculators;
using HrManagement.Domain.Entities;
using HrManagement.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace HrManagement.Application.Services;

public sealed class ReportService(
    IAppDbContext db,
    ICurrentUserService currentUser,
    IClock clock,
    IAttendanceExcelExporter excelExporter)
{
    public async Task<DashboardReportDto> GetDashboardAsync(CancellationToken ct = default)
    {
        var role = currentUser.Role ?? throw new UnauthorizedException("Not authenticated.");
        var myEmpId = currentUser.EmployeeId;
        var today = clock.CompanyToday;
        var trendStart = today.AddDays(-6);

        var empQuery = db.Employees
            .AsNoTracking()
            .Include(e => e.Department)
            .Where(e => e.IsActive);

        if (role == Role.Employee)
            empQuery = empQuery.Where(e => e.Id == myEmpId);
        else if (role == Role.Manager)
            empQuery = empQuery.Where(e => e.Id == myEmpId || e.ManagerId == myEmpId);

        var employees = await empQuery.ToListAsync(ct);
        var empIds = employees.Select(e => e.Id).ToHashSet();

        var records = await db.AttendanceRecords
            .AsNoTracking()
            .Where(a => empIds.Contains(a.EmployeeId) && a.Date >= trendStart && a.Date <= today)
            .ToListAsync(ct);

        var approvedLeaves = await db.LeaveRequests
            .AsNoTracking()
            .Where(l => empIds.Contains(l.EmployeeId) &&
                        l.Status == LeaveStatus.Approved &&
                        l.StartDate <= today &&
                        l.EndDate >= trendStart)
            .ToListAsync(ct);

        var todayRecords = records.Where(r => r.Date == today).ToList();
        var todayLeaves = approvedLeaves.Where(l => l.StartDate <= today && l.EndDate >= today).Select(l => l.EmployeeId).ToHashSet();

        var checkedInToday = todayRecords.Count(r => r.CheckInUtc.HasValue);
        var lateToday = todayRecords.Count(r => r.IsLate);
        var onLeaveToday = todayLeaves.Count;
        var checkedInIds = todayRecords.Where(r => r.CheckInUtc.HasValue).Select(r => r.EmployeeId).ToHashSet();
        var notYetCheckedInToday = employees.Count(e => !checkedInIds.Contains(e.Id) && !todayLeaves.Contains(e.Id));

        var pendingLeaveApprovals = role == Role.Employee
            ? 0
            : await db.LeaveRequests.CountAsync(
                l => l.Status == LeaveStatus.Pending && empIds.Contains(l.EmployeeId) && l.EmployeeId != myEmpId, ct);

        var pendingCorrectionApprovals = role == Role.Employee
            ? 0
            : await db.AttendanceCorrections.CountAsync(
                c => c.Status == CorrectionStatus.Pending && empIds.Contains(c.EmployeeId) && c.EmployeeId != myEmpId, ct);

        var trend = new List<DailyAttendanceTrendItem>();
        for (var d = trendStart; d <= today; d = d.AddDays(1))
        {
            var dayRecords = records.Where(r => r.Date == d).ToList();
            var dayLeaveCount = approvedLeaves.Count(l => l.StartDate <= d && l.EndDate >= d);
            trend.Add(new DailyAttendanceTrendItem(
                Date: d,
                Present: dayRecords.Count(r => r.Status == AttendanceStatus.Present),
                Late: dayRecords.Count(r => r.IsLate),
                Absent: dayRecords.Count(r => r.Status == AttendanceStatus.Absent),
                OnLeave: dayLeaveCount));
        }

        var breakdown = employees
            .GroupBy(e => new { e.DepartmentId, e.Department.Name })
            .Select(g =>
            {
                var deptEmpIds = g.Select(e => e.Id).ToHashSet();
                return new DepartmentBreakdownItem(
                    DepartmentId: g.Key.DepartmentId,
                    DepartmentName: g.Key.Name,
                    Headcount: g.Count(),
                    CheckedInToday: todayRecords.Count(r => deptEmpIds.Contains(r.EmployeeId) && r.CheckInUtc.HasValue),
                    LateToday: todayRecords.Count(r => deptEmpIds.Contains(r.EmployeeId) && r.IsLate),
                    OnLeaveToday: todayLeaves.Count(id => deptEmpIds.Contains(id)));
            })
            .OrderBy(b => b.DepartmentName)
            .ToList();

        return new DashboardReportDto(
            Date: today,
            Headcount: employees.Count,
            CheckedInToday: checkedInToday,
            LateToday: lateToday,
            OnLeaveToday: onLeaveToday,
            NotYetCheckedInToday: notYetCheckedInToday,
            PendingLeaveApprovals: pendingLeaveApprovals,
            PendingCorrectionApprovals: pendingCorrectionApprovals,
            SevenDayTrend: trend,
            DepartmentBreakdown: breakdown);
    }

    public async Task<IReadOnlyList<MonthlyAttendanceSummaryDto>> GetMonthlyAttendanceSummaryAsync(
        int year,
        int month,
        CancellationToken ct = default)
    {
        var (summary, _) = await BuildMonthlyDataAsync(year, month, ct);
        return summary;
    }

    public async Task<(byte[] Bytes, string FileName)> ExportMonthlyAttendanceExcelAsync(
        int year,
        int month,
        CancellationToken ct = default)
    {
        var (summary, daily) = await BuildMonthlyDataAsync(year, month, ct);
        var bytes = excelExporter.ExportMonthlyAttendance(year, month, summary, daily);
        return (bytes, $"attendance-{year}-{month:D2}.xlsx");
    }

    private async Task<(IReadOnlyList<MonthlyAttendanceSummaryDto> Summary, IReadOnlyList<AttendanceRecordDto> Daily)> BuildMonthlyDataAsync(
        int year,
        int month,
        CancellationToken ct)
    {
        var role = currentUser.Role ?? throw new UnauthorizedException("Not authenticated.");
        var myEmpId = currentUser.EmployeeId;

        var monthStart = new DateOnly(year, month, 1);
        var monthEnd = new DateOnly(year, month, DateTime.DaysInMonth(year, month));
        var asOf = clock.CompanyToday < monthEnd ? clock.CompanyToday : monthEnd;

        var empQuery = db.Employees
            .AsNoTracking()
            .Include(e => e.Department)
            .Include(e => e.Shift)
            .Where(e => e.IsActive && e.JoinDate <= monthEnd);

        if (role == Role.Employee)
            empQuery = empQuery.Where(e => e.Id == myEmpId);
        else if (role == Role.Manager)
            empQuery = empQuery.Where(e => e.Id == myEmpId || e.ManagerId == myEmpId);

        var employees = await empQuery.OrderBy(e => e.EmployeeCode).ToListAsync(ct);
        var empIds = employees.Select(e => e.Id).ToHashSet();

        var holidays = (await db.Holidays.AsNoTracking()
            .Where(h => h.Date >= monthStart && h.Date <= monthEnd)
            .Select(h => h.Date)
            .ToListAsync(ct)).ToHashSet();

        var records = await db.AttendanceRecords.AsNoTracking()
            .Include(a => a.Employee)
            .Where(a => empIds.Contains(a.EmployeeId) && a.Date >= monthStart && a.Date <= monthEnd)
            .OrderBy(a => a.Date)
            .ThenBy(a => a.Employee.EmployeeCode)
            .ToListAsync(ct);

        var leaves = await db.LeaveRequests.AsNoTracking()
            .Include(l => l.LeaveType)
            .Where(l => empIds.Contains(l.EmployeeId) &&
                        l.Status == LeaveStatus.Approved &&
                        l.StartDate <= monthEnd &&
                        l.EndDate >= monthStart)
            .ToListAsync(ct);

        var recordsByEmp = records.GroupBy(r => r.EmployeeId).ToDictionary(g => g.Key, g => (IReadOnlyList<AttendanceRecord>)g.ToList());
        var leavesByEmp = leaves.GroupBy(l => l.EmployeeId).ToDictionary(
            g => g.Key,
            g => (IReadOnlyList<ApprovedLeaveSlice>)g.Select(l => new ApprovedLeaveSlice(l.StartDate, l.EndDate, l.IsHalfDay, l.LeaveType.IsPaid)).ToList());

        var summary = new List<MonthlyAttendanceSummaryDto>();
        foreach (var emp in employees)
        {
            var facts = MonthlyFactsCalculator.Calculate(
                year,
                month,
                emp.JoinDate,
                emp.Shift.WorkingDays,
                holidays,
                recordsByEmp.GetValueOrDefault(emp.Id, Array.Empty<AttendanceRecord>()),
                leavesByEmp.GetValueOrDefault(emp.Id, Array.Empty<ApprovedLeaveSlice>()),
                asOfDate: asOf);

            summary.Add(new MonthlyAttendanceSummaryDto(
                emp.Id,
                emp.EmployeeCode,
                emp.FullName,
                emp.Department.Name,
                facts.TotalWorkingDaysInMonth,
                facts.WorkedDays,
                facts.AbsentDays,
                facts.PaidLeaveDays,
                facts.UnpaidLeaveDays,
                facts.LateArrivals,
                facts.TotalOvertimeMinutes));
        }

        var daily = records.Select(a => new AttendanceRecordDto(
            a.Id,
            a.EmployeeId,
            a.Employee.EmployeeCode,
            a.Employee.FullName,
            a.Date,
            a.CheckInUtc,
            a.CheckOutUtc,
            a.Status,
            a.IsLate,
            a.LateMinutes,
            a.EarlyLeaveMinutes,
            a.OvertimeMinutes,
            a.WorkedMinutes,
            a.IsMissingCheckout,
            a.IsManualEntry,
            a.Notes)).ToList();

        return (summary, daily);
    }
}
