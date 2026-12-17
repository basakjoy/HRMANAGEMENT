using HrManagement.Domain.Abstractions;
using Microsoft.Extensions.Configuration;

namespace HrManagement.Infrastructure.Services;

public sealed class SystemClock : IClock
{
    public SystemClock(IConfiguration configuration)
    {
        var tzId = configuration["Company:TimeZone"] ?? "Asia/Dhaka";
        CompanyTimeZone = TimeZoneInfo.FindSystemTimeZoneById(tzId);
    }

    public DateTime UtcNow => DateTime.UtcNow;
    public TimeZoneInfo CompanyTimeZone { get; }
}
