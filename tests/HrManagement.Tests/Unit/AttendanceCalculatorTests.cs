using FluentAssertions;
using HrManagement.Domain.Calculators;
using HrManagement.Domain.Entities;
using HrManagement.Domain.Enums;

namespace HrManagement.Tests.Unit;

public class AttendanceCalculatorTests
{
    private static readonly TimeZoneInfo DhakaTz = TimeZoneInfo.FindSystemTimeZoneById("Asia/Dhaka");

    private static Shift CreateDefaultShift() => new()
    {
        Name = "Regular",
        StartTime = new TimeOnly(9, 0),
        EndTime = new TimeOnly(17, 0),
        GraceMinutes = 15,
        WorkingDays = WorkingDayMask.DefaultSunThu
    };

    private static DateTime ToUtc(DateOnly date, TimeOnly time) =>
        TimeZoneInfo.ConvertTimeToUtc(date.ToDateTime(time, DateTimeKind.Unspecified), DhakaTz);

    [Fact]
    public void OnTimeCheckInAndOut_ReturnsPresentWithZeroPenalties()
    {
        var date = new DateOnly(2026, 12, 16); // Wednesday
        var shift = CreateDefaultShift();

        var result = AttendanceCalculator.Calculate(
            ToUtc(date, new TimeOnly(8, 55)),
            ToUtc(date, new TimeOnly(17, 5)),
            date,
            shift,
            DhakaTz);

        result.Status.Should().Be(AttendanceStatus.Present);
        result.IsLate.Should().BeFalse();
        result.LateMinutes.Should().Be(0);
        result.EarlyLeaveMinutes.Should().Be(0);
        result.OvertimeMinutes.Should().Be(0);
        result.WorkedMinutes.Should().Be(490);
    }

    [Fact]
    public void CheckInWithinGrace_IsNotLate()
    {
        var date = new DateOnly(2026, 12, 16);
        var shift = CreateDefaultShift();

        var result = AttendanceCalculator.Calculate(
            ToUtc(date, new TimeOnly(9, 15)),
            ToUtc(date, new TimeOnly(17, 0)),
            date,
            shift,
            DhakaTz);

        result.Status.Should().Be(AttendanceStatus.Present);
        result.IsLate.Should().BeFalse();
        result.LateMinutes.Should().Be(0);
    }

    [Fact]
    public void CheckInPastGrace_IsLateWithMinutesFromShiftStart()
    {
        var date = new DateOnly(2026, 12, 16);
        var shift = CreateDefaultShift();

        var result = AttendanceCalculator.Calculate(
            ToUtc(date, new TimeOnly(9, 20)),
            ToUtc(date, new TimeOnly(17, 0)),
            date,
            shift,
            DhakaTz);

        result.Status.Should().Be(AttendanceStatus.Late);
        result.IsLate.Should().BeTrue();
        result.LateMinutes.Should().Be(20);
    }

    [Fact]
    public void EarlyCheckout_CalculatesEarlyLeaveMinutes()
    {
        var date = new DateOnly(2026, 12, 16);
        var shift = CreateDefaultShift();

        var result = AttendanceCalculator.Calculate(
            ToUtc(date, new TimeOnly(9, 0)),
            ToUtc(date, new TimeOnly(16, 15)),
            date,
            shift,
            DhakaTz);

        result.Status.Should().Be(AttendanceStatus.Present);
        result.EarlyLeaveMinutes.Should().Be(45);
        result.WorkedMinutes.Should().Be(435);
    }

    [Fact]
    public void OvertimeAtOrBelow30Minutes_IsZero()
    {
        var date = new DateOnly(2026, 12, 16);
        var shift = CreateDefaultShift();

        var result = AttendanceCalculator.Calculate(
            ToUtc(date, new TimeOnly(9, 0)),
            ToUtc(date, new TimeOnly(17, 30)),
            date,
            shift,
            DhakaTz);

        result.OvertimeMinutes.Should().Be(0);
    }

    [Fact]
    public void OvertimeAbove30Minutes_CountsAllMinutesAfterShiftEnd()
    {
        var date = new DateOnly(2026, 12, 16);
        var shift = CreateDefaultShift();

        var result = AttendanceCalculator.Calculate(
            ToUtc(date, new TimeOnly(9, 0)),
            ToUtc(date, new TimeOnly(18, 15)),
            date,
            shift,
            DhakaTz);

        result.OvertimeMinutes.Should().Be(75);
    }

    [Fact]
    public void WorkedUnder50PercentOfShift_ReturnsHalfDayStatus()
    {
        var date = new DateOnly(2026, 12, 16);
        var shift = CreateDefaultShift(); // 8h = 480 min, 50% = 240 min

        var result = AttendanceCalculator.Calculate(
            ToUtc(date, new TimeOnly(9, 30)), // Late too!
            ToUtc(date, new TimeOnly(12, 30)), // 180 min < 240 min
            date,
            shift,
            DhakaTz);

        result.Status.Should().Be(AttendanceStatus.HalfDay);
        result.IsLate.Should().BeTrue();
        result.WorkedMinutes.Should().Be(180);
    }
}
