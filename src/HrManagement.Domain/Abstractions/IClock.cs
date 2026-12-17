namespace HrManagement.Domain.Abstractions;

public interface IClock
{
    DateTime UtcNow { get; }
    TimeZoneInfo CompanyTimeZone { get; }

    DateTime CompanyNow => TimeZoneInfo.ConvertTimeFromUtc(
        DateTime.SpecifyKind(UtcNow, DateTimeKind.Utc),
        CompanyTimeZone);

    DateOnly CompanyToday => DateOnly.FromDateTime(CompanyNow);

    DateOnly ToCompanyDate(DateTime utcDateTime) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(
            DateTime.SpecifyKind(utcDateTime, DateTimeKind.Utc),
            CompanyTimeZone));

    TimeOnly ToCompanyTime(DateTime utcDateTime) =>
        TimeOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(
            DateTime.SpecifyKind(utcDateTime, DateTimeKind.Utc),
            CompanyTimeZone));

    DateTime ToUtc(DateOnly date, TimeOnly time)
    {
        var local = date.ToDateTime(time, DateTimeKind.Unspecified);
        return TimeZoneInfo.ConvertTimeToUtc(local, CompanyTimeZone);
    }
}
