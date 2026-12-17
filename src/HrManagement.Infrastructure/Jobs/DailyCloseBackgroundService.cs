using HrManagement.Application.Services;
using HrManagement.Domain.Abstractions;
using HrManagement.Domain.Calculators;
using HrManagement.Domain.Entities;
using HrManagement.Domain.Enums;
using HrManagement.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace HrManagement.Infrastructure.Jobs;

public sealed class DailyCloseBackgroundService(
    IServiceScopeFactory scopeFactory,
    IClock clock,
    ILogger<DailyCloseBackgroundService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await RunOnceAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Error in DailyCloseBackgroundService");
            }

            await Task.Delay(TimeSpan.FromHours(1), stoppingToken);
        }
    }

    public async Task RunOnceAsync(CancellationToken ct = default)
    {
        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var leaveService = scope.ServiceProvider.GetRequiredService<LeaveService>();

        var previousAuditSetting = db.DisableAudit;
        db.DisableAudit = true;

        try
        {
            var today = clock.CompanyToday;
            var startDate = today.AddDays(-3);
            var endDate = today.AddDays(-1);

            var employees = await db.Employees
                .Include(e => e.Shift)
                .Where(e => e.IsActive)
                .ToListAsync(ct);

            var holidays = (await db.Holidays
                .AsNoTracking()
                .Where(h => h.Date >= startDate && h.Date <= endDate)
                .Select(h => h.Date)
                .ToListAsync(ct)).ToHashSet();

            var existingRecords = await db.AttendanceRecords
                .Where(a => a.Date >= startDate && a.Date <= endDate)
                .ToListAsync(ct);

            var approvedLeaves = await db.LeaveRequests
                .AsNoTracking()
                .Where(l => l.Status == LeaveStatus.Approved &&
                            !l.IsHalfDay &&
                            l.StartDate <= endDate &&
                            l.EndDate >= startDate)
                .ToListAsync(ct);

            var recordsByKey = existingRecords.ToDictionary(r => (r.EmployeeId, r.Date));

            foreach (var emp in employees)
            {
                for (var d = startDate; d <= endDate; d = d.AddDays(1))
                {
                    if (d < emp.JoinDate)
                        continue;

                    if (!WorkingDayHelper.IsWorkingDay(d, emp.Shift.WorkingDays, holidays))
                        continue;

                    if (recordsByKey.TryGetValue((emp.Id, d), out var existing))
                    {
                        if (existing.CheckInUtc.HasValue && !existing.CheckOutUtc.HasValue && !existing.IsMissingCheckout)
                        {
                            existing.IsMissingCheckout = true;
                        }
                        continue;
                    }

                    var onApprovedLeave = approvedLeaves.Any(l =>
                        l.EmployeeId == emp.Id && l.StartDate <= d && l.EndDate >= d);

                    if (!onApprovedLeave)
                    {
                        var absent = new AttendanceRecord
                        {
                            EmployeeId = emp.Id,
                            Date = d,
                            Status = AttendanceStatus.Absent,
                            IsManualEntry = false,
                            Notes = "Auto-marked Absent by daily close job"
                        };
                        db.AttendanceRecords.Add(absent);
                        recordsByKey[(emp.Id, d)] = absent;
                    }
                }
            }

            await db.SaveChangesAsync(ct);

            // Ensure leave balances exist for current year
            foreach (var emp in employees)
            {
                await leaveService.EnsureEmployeeBalancesForYearAsync(emp.Id, today.Year, ct);
            }
        }
        finally
        {
            db.DisableAudit = previousAuditSetting;
        }
    }
}
