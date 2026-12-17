using HrManagement.Application.Abstractions;
using HrManagement.Domain.Abstractions;
using HrManagement.Domain.Enums;

namespace HrManagement.Tests.TestHelpers;

public sealed class FakeClock : IClock
{
    public FakeClock(DateTime utcNow, string timeZoneId = "Asia/Dhaka")
    {
        UtcNow = DateTime.SpecifyKind(utcNow, DateTimeKind.Utc);
        CompanyTimeZone = TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
    }

    public DateTime UtcNow { get; set; }
    public TimeZoneInfo CompanyTimeZone { get; }

    public void SetCompanyLocal(DateOnly date, TimeOnly time)
    {
        var local = date.ToDateTime(time, DateTimeKind.Unspecified);
        UtcNow = TimeZoneInfo.ConvertTimeToUtc(local, CompanyTimeZone);
    }

    public DateTime ToUtc(DateOnly date, TimeOnly time) =>
        TimeZoneInfo.ConvertTimeToUtc(date.ToDateTime(time, DateTimeKind.Unspecified), CompanyTimeZone);
}

public sealed class FakeCurrentUserService : ICurrentUserService
{
    public Guid? UserId { get; set; }
    public Guid? EmployeeId { get; set; }
    public string? Email { get; set; }
    public Role? Role { get; set; }
    public bool IsAuthenticated => UserId.HasValue;
}

public sealed class NoOpNotificationDispatcher : INotificationDispatcher
{
    public List<(Guid UserId, string Title, string Message, string Type)> Sent { get; } = [];

    public Task SendAsync(Guid userAccountId, string title, string message, string type = "Info", string? referenceId = null, CancellationToken ct = default)
    {
        Sent.Add((userAccountId, title, message, type));
        return Task.CompletedTask;
    }
}
