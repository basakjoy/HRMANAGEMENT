using HrManagement.Domain.Enums;

namespace HrManagement.Domain.Calculators;

public static class WorkingDayHelper
{
    public static WorkingDayMask ToMask(DayOfWeek dayOfWeek) => dayOfWeek switch
    {
        DayOfWeek.Sunday => WorkingDayMask.Sunday,
        DayOfWeek.Monday => WorkingDayMask.Monday,
        DayOfWeek.Tuesday => WorkingDayMask.Tuesday,
        DayOfWeek.Wednesday => WorkingDayMask.Wednesday,
        DayOfWeek.Thursday => WorkingDayMask.Thursday,
        DayOfWeek.Friday => WorkingDayMask.Friday,
        DayOfWeek.Saturday => WorkingDayMask.Saturday,
        _ => WorkingDayMask.None
    };

    public static bool IsWorkingDay(DateOnly date, WorkingDayMask workingDays, IReadOnlySet<DateOnly> holidays)
    {
        var flag = ToMask(date.DayOfWeek);
        return (workingDays & flag) == flag && !holidays.Contains(date);
    }

    public static int CountWorkingDays(
        DateOnly startDate,
        DateOnly endDate,
        WorkingDayMask workingDays,
        IReadOnlySet<DateOnly> holidays)
    {
        if (endDate < startDate)
            return 0;

        var count = 0;
        for (var d = startDate; d <= endDate; d = d.AddDays(1))
        {
            if (IsWorkingDay(d, workingDays, holidays))
                count++;
        }

        return count;
    }
}
