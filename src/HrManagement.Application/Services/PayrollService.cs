using HrManagement.Application.Abstractions;
using HrManagement.Application.Common;
using HrManagement.Application.DTOs;
using HrManagement.Domain.Abstractions;
using HrManagement.Domain.Calculators;
using HrManagement.Domain.Entities;
using HrManagement.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace HrManagement.Application.Services;

public sealed class PayrollService(
    IAppDbContext db,
    ICurrentUserService currentUser,
    IClock clock,
    CompanySettings companySettings,
    IPayslipPdfGenerator pdfGenerator)
{
    public async Task<PayrollRunDto> GenerateAsync(GeneratePayrollRequest request, CancellationToken ct = default)
    {
        var monthStart = new DateOnly(request.Year, request.Month, 1);
        var monthEnd = new DateOnly(request.Year, request.Month, DateTime.DaysInMonth(request.Year, request.Month));

        var existingRun = await db.PayrollRuns
            .Include(r => r.Payslips)
            .FirstOrDefaultAsync(r => r.Year == request.Year && r.Month == request.Month, ct);

        if (existingRun is not null && existingRun.Status == PayrollRunStatus.Finalized)
            throw new ConflictException($"Payroll for {request.Year}-{request.Month:D2} is already finalized and locked.");

        PayrollRun run;
        if (existingRun is not null)
        {
            db.Payslips.RemoveRange(existingRun.Payslips);
            existingRun.Payslips.Clear();
            existingRun.GeneratedAtUtc = clock.UtcNow;
            run = existingRun;
        }
        else
        {
            run = new PayrollRun
            {
                Year = request.Year,
                Month = request.Month,
                Status = PayrollRunStatus.Draft,
                GeneratedAtUtc = clock.UtcNow
            };
            db.PayrollRuns.Add(run);
        }

        var overtimeMultiplier = companySettings.OvertimeMultiplier;
        var defaultShiftHours = companySettings.ShiftHoursPerDay;

        var employees = await db.Employees
            .AsNoTracking()
            .Include(e => e.Department)
            .Include(e => e.Shift)
            .Where(e => e.IsActive && e.JoinDate <= monthEnd)
            .OrderBy(e => e.EmployeeCode)
            .ToListAsync(ct);

        var holidays = (await db.Holidays
            .AsNoTracking()
            .Where(h => h.Date >= monthStart && h.Date <= monthEnd)
            .Select(h => h.Date)
            .ToListAsync(ct)).ToHashSet();

        var records = await db.AttendanceRecords
            .AsNoTracking()
            .Where(a => a.Date >= monthStart && a.Date <= monthEnd)
            .ToListAsync(ct);

        var approvedLeaves = await db.LeaveRequests
            .AsNoTracking()
            .Include(l => l.LeaveType)
            .Where(l => l.Status == LeaveStatus.Approved &&
                        l.StartDate <= monthEnd &&
                        l.EndDate >= monthStart)
            .ToListAsync(ct);

        var recordsByEmp = records.GroupBy(r => r.EmployeeId).ToDictionary(g => g.Key, g => (IReadOnlyList<AttendanceRecord>)g.ToList());
        var leavesByEmp = approvedLeaves.GroupBy(l => l.EmployeeId).ToDictionary(
            g => g.Key,
            g => (IReadOnlyList<ApprovedLeaveSlice>)g.Select(l => new ApprovedLeaveSlice(l.StartDate, l.EndDate, l.IsHalfDay, l.LeaveType.IsPaid)).ToList());

        foreach (var emp in employees)
        {
            var empRecords = recordsByEmp.GetValueOrDefault(emp.Id, Array.Empty<AttendanceRecord>());
            var empLeaves = leavesByEmp.GetValueOrDefault(emp.Id, Array.Empty<ApprovedLeaveSlice>());

            var facts = MonthlyFactsCalculator.Calculate(
                request.Year,
                request.Month,
                emp.JoinDate,
                emp.Shift.WorkingDays,
                holidays,
                empRecords,
                empLeaves,
                asOfDate: monthEnd);

            var shiftHours = emp.Shift.EndTime > emp.Shift.StartTime
                ? (decimal)(emp.Shift.EndTime - emp.Shift.StartTime).TotalHours
                : defaultShiftHours;

            var calc = PayrollCalculator.Calculate(new PayrollCalculationInput(
                BaseSalary: emp.BaseSalary,
                Allowances: emp.Allowances,
                TotalWorkingDaysInMonth: facts.TotalWorkingDaysInMonth,
                EligibleWorkingDays: facts.EligibleWorkingDays,
                AbsentDays: facts.AbsentDays,
                UnpaidLeaveDays: facts.UnpaidLeaveDays,
                LateArrivals: facts.LateArrivals,
                TotalOvertimeMinutes: facts.TotalOvertimeMinutes,
                OvertimeMultiplier: overtimeMultiplier,
                ShiftHoursPerDay: shiftHours > 0 ? shiftHours : defaultShiftHours));

            var payslip = new Payslip
            {
                PayrollRunId = run.Id,
                EmployeeId = emp.Id,
                EmployeeCode = emp.EmployeeCode,
                EmployeeName = emp.FullName,
                DepartmentName = emp.Department.Name,
                Designation = emp.Designation,
                Year = request.Year,
                Month = request.Month,
                TotalWorkingDays = facts.TotalWorkingDaysInMonth,
                WorkedDays = facts.WorkedDays,
                AbsentDays = facts.AbsentDays,
                UnpaidLeaveDays = facts.UnpaidLeaveDays,
                LateArrivals = facts.LateArrivals,
                LatePenaltyDays = calc.LatePenaltyDays,
                OvertimeHours = calc.OvertimeHours,
                BaseSalary = emp.BaseSalary,
                Allowances = emp.Allowances,
                ProRatedBase = calc.ProRatedBase,
                ProRatedAllowances = calc.ProRatedAllowances,
                OvertimePay = calc.OvertimePay,
                GrossPay = calc.GrossPay,
                AbsentDeduction = calc.AbsentDeduction,
                UnpaidLeaveDeduction = calc.UnpaidLeaveDeduction,
                LateDeduction = calc.LateDeduction,
                TotalDeductions = calc.TotalDeductions,
                NetPay = calc.NetPay
            };

            run.Payslips.Add(payslip);
        }

        await db.SaveChangesAsync(ct);
        return MapRunDto(run);
    }

    public async Task<PayrollRunDto> FinalizeAsync(Guid runId, CancellationToken ct = default)
    {
        var run = await db.PayrollRuns
            .Include(r => r.Payslips)
            .FirstOrDefaultAsync(r => r.Id == runId, ct)
            ?? throw new NotFoundException("Payroll run not found.");

        if (run.Status == PayrollRunStatus.Finalized)
            throw new BadRequestException("Payroll run is already finalized.");

        var monthEnd = new DateOnly(run.Year, run.Month, DateTime.DaysInMonth(run.Year, run.Month));
        if (clock.CompanyToday <= monthEnd)
            throw new BadRequestException("Payroll run can only be finalized after the month has ended.");

        run.Status = PayrollRunStatus.Finalized;
        run.FinalizedAtUtc = clock.UtcNow;
        run.FinalizedByUserId = currentUser.UserId;

        await db.SaveChangesAsync(ct);
        return MapRunDto(run);
    }

    public async Task<PagedResult<PayrollRunDto>> GetRunsAsync(PaginationQuery paging, CancellationToken ct = default)
    {
        var query = db.PayrollRuns
            .AsNoTracking()
            .Include(r => r.Payslips)
            .OrderByDescending(r => r.Year)
            .ThenByDescending(r => r.Month);

        var total = await query.CountAsync(ct);
        var runs = await query.Skip(paging.Skip).Take(paging.NormalizedPageSize).ToListAsync(ct);
        var items = runs.Select(MapRunDto).ToList();
        return new PagedResult<PayrollRunDto>(items, paging.NormalizedPage, paging.NormalizedPageSize, total);
    }

    public async Task<PagedResult<PayslipDto>> GetPayslipsAsync(
        PaginationQuery paging,
        int? year = null,
        int? month = null,
        Guid? employeeId = null,
        CancellationToken ct = default)
    {
        var role = currentUser.Role ?? throw new UnauthorizedException("Not authenticated.");
        var myEmpId = currentUser.EmployeeId;

        var query = db.Payslips
            .AsNoTracking()
            .Include(p => p.PayrollRun)
            .AsQueryable();

        if (role is not (Role.Admin or Role.HR))
        {
            query = query.Where(p => p.EmployeeId == myEmpId && p.PayrollRun.Status == PayrollRunStatus.Finalized);
        }
        else if (employeeId.HasValue)
        {
            query = query.Where(p => p.EmployeeId == employeeId.Value);
        }

        if (year.HasValue)
            query = query.Where(p => p.Year == year.Value);
        if (month.HasValue)
            query = query.Where(p => p.Month == month.Value);

        query = query.OrderByDescending(p => p.Year).ThenByDescending(p => p.Month).ThenBy(p => p.EmployeeCode);

        var total = await query.CountAsync(ct);
        var slips = await query.Skip(paging.Skip).Take(paging.NormalizedPageSize).ToListAsync(ct);
        var items = slips.Select(MapPayslipDto).ToList();
        return new PagedResult<PayslipDto>(items, paging.NormalizedPage, paging.NormalizedPageSize, total);
    }

    public async Task<(byte[] PdfBytes, string FileName)> DownloadPayslipPdfAsync(Guid payslipId, CancellationToken ct = default)
    {
        var role = currentUser.Role ?? throw new UnauthorizedException("Not authenticated.");
        var payslip = await db.Payslips
            .AsNoTracking()
            .Include(p => p.PayrollRun)
            .FirstOrDefaultAsync(p => p.Id == payslipId, ct)
            ?? throw new NotFoundException("Payslip not found.");

        if (role is not (Role.Admin or Role.HR))
        {
            if (payslip.EmployeeId != currentUser.EmployeeId)
                throw new ForbiddenException("You can only download your own payslips.");
            if (payslip.PayrollRun.Status != PayrollRunStatus.Finalized)
                throw new ForbiddenException("Payslip is not finalized yet.");
        }

        var bytes = pdfGenerator.Generate(payslip);
        var fileName = $"payslip-{payslip.EmployeeCode}-{payslip.Year}-{payslip.Month:D2}.pdf";
        return (bytes, fileName);
    }

    private static PayrollRunDto MapRunDto(PayrollRun run) => new(
        run.Id,
        run.Year,
        run.Month,
        run.Status,
        run.GeneratedAtUtc,
        run.FinalizedAtUtc,
        run.Payslips.Count,
        run.Payslips.Sum(p => p.NetPay));

    private static PayslipDto MapPayslipDto(Payslip p) => new(
        p.Id,
        p.PayrollRunId,
        p.EmployeeId,
        p.EmployeeCode,
        p.EmployeeName,
        p.DepartmentName,
        p.Designation,
        p.Year,
        p.Month,
        p.PayrollRun.Status,
        p.TotalWorkingDays,
        p.WorkedDays,
        p.AbsentDays,
        p.UnpaidLeaveDays,
        p.LateArrivals,
        p.LatePenaltyDays,
        p.OvertimeHours,
        p.BaseSalary,
        p.Allowances,
        p.ProRatedBase,
        p.ProRatedAllowances,
        p.OvertimePay,
        p.GrossPay,
        p.AbsentDeduction,
        p.UnpaidLeaveDeduction,
        p.LateDeduction,
        p.TotalDeductions,
        p.NetPay);
}
