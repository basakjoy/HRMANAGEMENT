using FluentAssertions;
using HrManagement.Domain.Calculators;
using HrManagement.Domain.Entities;
using HrManagement.Domain.Enums;

namespace HrManagement.Tests.Unit;

public class MonthlyFactsCalculatorTests
{
    [Fact]
    public void ExcludesWeekendsAndHolidays_AndCountsPaidAndUnpaidLeaves()
    {
        // Dec 2026: Sun-Thu working days. Dec 16 is Victory Day (Wednesday) holiday.
        var holidays = new HashSet<DateOnly> { new(2026, 12, 16) };
        var records = new List<AttendanceRecord>
        {
            new() { Date = new DateOnly(2026, 12, 1), Status = AttendanceStatus.Present },
            new() { Date = new DateOnly(2026, 12, 2), Status = AttendanceStatus.Late, IsLate = true },
            new() { Date = new DateOnly(2026, 12, 3), Status = AttendanceStatus.Absent }
        };
        var leaves = new List<ApprovedLeaveSlice>
        {
            new(new DateOnly(2026, 12, 6), new DateOnly(2026, 12, 6), false, true),  // 1 paid
            new(new DateOnly(2026, 12, 7), new DateOnly(2026, 12, 7), false, false)  // 1 unpaid
        };

        var facts = MonthlyFactsCalculator.Calculate(
            2026,
            12,
            new DateOnly(2025, 1, 1),
            WorkingDayMask.DefaultSunThu,
            holidays,
            records,
            leaves,
            asOfDate: new DateOnly(2026, 12, 7));

        facts.WorkedDays.Should().Be(2);
        facts.AbsentDays.Should().Be(1);
        facts.PaidLeaveDays.Should().Be(1m);
        facts.UnpaidLeaveDays.Should().Be(1m);
        facts.LateArrivals.Should().Be(1);
    }

    [Fact]
    public void HalfDayLeaveWithAttendance_CountsBothHalfDayLeaveAndWorkedDay()
    {
        var holidays = new HashSet<DateOnly>();
        var records = new List<AttendanceRecord>
        {
            new() { Date = new DateOnly(2026, 12, 6), Status = AttendanceStatus.HalfDay, OvertimeMinutes = 0 }
        };
        var leaves = new List<ApprovedLeaveSlice>
        {
            new(new DateOnly(2026, 12, 6), new DateOnly(2026, 12, 6), IsHalfDay: true, IsPaid: true)
        };

        var facts = MonthlyFactsCalculator.Calculate(
            2026,
            12,
            new DateOnly(2026, 12, 6),
            WorkingDayMask.DefaultSunThu,
            holidays,
            records,
            leaves,
            asOfDate: new DateOnly(2026, 12, 6));

        facts.PaidLeaveDays.Should().Be(0.5m);
        facts.WorkedDays.Should().Be(1);
        facts.AbsentDays.Should().Be(0);
    }

    [Fact]
    public void MidMonthJoiner_OnlyCountsEligibleWorkingDaysFromJoinDate()
    {
        var holidays = new HashSet<DateOnly> { new(2026, 12, 16) };
        var joinDate = new DateOnly(2026, 12, 15);

        var facts = MonthlyFactsCalculator.Calculate(
            2026,
            12,
            joinDate,
            WorkingDayMask.DefaultSunThu,
            holidays,
            Array.Empty<AttendanceRecord>(),
            Array.Empty<ApprovedLeaveSlice>(),
            asOfDate: new DateOnly(2026, 12, 31));

        facts.TotalWorkingDaysInMonth.Should().BeGreaterThan(facts.EligibleWorkingDays);
        facts.AbsentDays.Should().Be(facts.EligibleWorkingDays);
    }
}
