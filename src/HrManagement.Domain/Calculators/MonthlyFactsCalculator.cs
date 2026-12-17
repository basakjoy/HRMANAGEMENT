using HrManagement.Domain.Entities;
using HrManagement.Domain.Enums;

namespace HrManagement.Domain.Calculators;

public sealed record MonthlyAttendanceFacts(
    int TotalWorkingDaysInMonth,
    int EligibleWorkingDays,
    int WorkedDays,
    int AbsentDays,
    decimal PaidLeaveDays,
    decimal UnpaidLeaveDays,
    int LateArrivals,
    int TotalOvertimeMinutes);

public sealed record ApprovedLeaveSlice(
    DateOnly StartDate,
    DateOnly EndDate,
    bool IsHalfDay,
    bool IsPaid);

public static class MonthlyFactsCalculator
{
    public static MonthlyAttendanceFacts Calculate(
        int year,
        int month,
        DateOnly joinDate,
        WorkingDayMask workingDays,
        IReadOnlySet<DateOnly> holidays,
        IReadOnlyList<AttendanceRecord> attendanceRecords,
        IReadOnlyList<ApprovedLeaveSlice> approvedLeaves,
        DateOnly? asOfDate = null)
    {
        var monthStart = new DateOnly(year, month, 1);
        var monthEnd = new DateOnly(year, month, DateTime.DaysInMonth(year, month));
        var effectiveEnd = asOfDate.HasValue && asOfDate.Value < monthEnd ? asOfDate.Value : monthEnd;

        var totalWorkingDaysInMonth = WorkingDayHelper.CountWorkingDays(monthStart, monthEnd, workingDays, holidays);
        var eligibleStart = joinDate > monthStart ? joinDate : monthStart;
        var eligibleWorkingDays = WorkingDayHelper.CountWorkingDays(eligibleStart, monthEnd, workingDays, holidays);

        var recordsByDate = attendanceRecords
            .GroupBy(r => r.Date)
            .ToDictionary(g => g.Key, g => g.First());

        var workedDays = 0;
        var absentDays = 0;
        var paidLeaveDays = 0m;
        var unpaidLeaveDays = 0m;
        var lateArrivals = 0;
        var totalOvertimeMinutes = 0;

        for (var d = eligibleStart; d <= effectiveEnd; d = d.AddDays(1))
        {
            if (!WorkingDayHelper.IsWorkingDay(d, workingDays, holidays))
                continue;

            var leaveForDay = approvedLeaves.FirstOrDefault(l => d >= l.StartDate && d <= l.EndDate);
            recordsByDate.TryGetValue(d, out var record);

            if (leaveForDay is not null)
            {
                var leaveWeight = leaveForDay.IsHalfDay ? 0.5m : 1.0m;
                if (leaveForDay.IsPaid)
                    paidLeaveDays += leaveWeight;
                else
                    unpaidLeaveDays += leaveWeight;

                // On a half-day leave, the employee may also have an attendance record for the other half.
                if (leaveForDay.IsHalfDay && record is not null && record.Status != AttendanceStatus.Absent)
                {
                    workedDays++;
                    if (record.IsLate) lateArrivals++;
                    totalOvertimeMinutes += record.OvertimeMinutes;
                }

                continue;
            }

            if (record is null || record.Status == AttendanceStatus.Absent)
            {
                absentDays++;
                continue;
            }

            workedDays++;
            if (record.IsLate) lateArrivals++;
            totalOvertimeMinutes += record.OvertimeMinutes;
        }

        return new MonthlyAttendanceFacts(
            TotalWorkingDaysInMonth: totalWorkingDaysInMonth,
            EligibleWorkingDays: eligibleWorkingDays,
            WorkedDays: workedDays,
            AbsentDays: absentDays,
            PaidLeaveDays: paidLeaveDays,
            UnpaidLeaveDays: unpaidLeaveDays,
            LateArrivals: lateArrivals,
            TotalOvertimeMinutes: totalOvertimeMinutes);
    }
}
