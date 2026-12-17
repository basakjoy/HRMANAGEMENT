using FluentValidation;
using HrManagement.Application.Services;
using Microsoft.Extensions.DependencyInjection;

namespace HrManagement.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly);

        services.AddScoped<AuthService>();
        services.AddScoped<OrgService>();
        services.AddScoped<EmployeeService>();
        services.AddScoped<AttendanceService>();
        services.AddScoped<LeaveService>();
        services.AddScoped<PayrollService>();
        services.AddScoped<NotificationService>();
        services.AddScoped<AuditLogService>();
        services.AddScoped<ReportService>();

        return services;
    }
}
