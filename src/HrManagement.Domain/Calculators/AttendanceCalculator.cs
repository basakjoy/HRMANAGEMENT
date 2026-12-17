using HrManagement.Domain.Entities;
using HrManagement.Domain.Enums;

namespace HrManagement.Domain.Calculators;

public sealed record AttendanceCalculationResult(
    AttendanceStatus Status,
    bool IsLate,
    int LateMinutes,
    int EarlyLeaveMinutes,
    int OvertimeMinutes,
    int WorkedMinutes);

public static class AttendanceCalculator
{
    public const int OvertimeThresholdMinutes = 30;

    /// <summary>
    /// Evaluates check-in and optional check-out timestamps against a shift in the company time zone.
    /// </summary>
    public static AttendanceCalculationResult Calculate(
        DateTime checkInUtc,
        DateTime? checkOutUtc,
        DateOnly attendanceDate,
        Shift shift,
        TimeZoneInfo companyTimeZone)
    {
        var shiftStartLocal = attendanceDate.ToDateTime(shift.StartTime);
        var shiftEndLocal = shift.EndTime > shift.StartTime
            ? attendanceDate.ToDateTime(shift.EndTime)
            : attendanceDate.AddDays(1).ToDateTime(shift.EndTime);

        var shiftDurationMinutes = (int)Math.Round((shiftEndLocal - shiftStartLocal).TotalMinutes);
        var graceDeadlineLocal = shiftStartLocal.AddMinutes(shift.GraceMinutes);

        var checkInLocal = TimeZoneInfo.ConvertTimeFromUtc(
            DateTime.SpecifyKind(checkInUtc, DateTimeKind.Utc),
            companyTimeZone);

        var isLate = checkInLocal > graceDeadlineLocal;
        var lateMinutes = isLate
            ? Math.Max(1, (int)Math.Floor((checkInLocal - shiftStartLocal).TotalMinutes))
            : 0;

        if (!checkOutUtc.HasValue)
        {
            return new AttendanceCalculationResult(
                Status: isLate ? AttendanceStatus.Late : AttendanceStatus.Present,
                IsLate: isLate,
                LateMinutes: lateMinutes,
                EarlyLeaveMinutes: 0,
                OvertimeMinutes: 0,
                WorkedMinutes: 0);
        }

        var checkOutLocal = TimeZoneInfo.ConvertTimeFromUtc(
            DateTime.SpecifyKind(checkOutUtc.Value, DateTimeKind.Utc),
            companyTimeZone);

        var workedMinutes = Math.Max(0, (int)Math.Floor((checkOutLocal - checkInLocal).TotalMinutes));

        var earlyLeaveMinutes = checkOutLocal < shiftEndLocal
            ? Math.Max(0, (int)Math.Floor((shiftEndLocal - checkOutLocal).TotalMinutes))
            : 0;

        var overtimeMinutes = checkOutLocal > shiftEndLocal.AddMinutes(OvertimeThresholdMinutes)
            ? (int)Math.Floor((checkOutLocal - shiftEndLocal).TotalMinutes)
            : 0;

        var isHalfDay = shiftDurationMinutes > 0 && workedMinutes < shiftDurationMinutes * 0.5;

        var status = isHalfDay
            ? AttendanceStatus.HalfDay
            : (isLate ? AttendanceStatus.Late : AttendanceStatus.Present);

        return new AttendanceCalculationResult(
            Status: status,
            IsLate: isLate,
            LateMinutes: lateMinutes,
            EarlyLeaveMinutes: earlyLeaveMinutes,
            OvertimeMinutes: overtimeMinutes,
            WorkedMinutes: workedMinutes);
    }
}
