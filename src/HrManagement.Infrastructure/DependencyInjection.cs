using HrManagement.Application.Abstractions;
using HrManagement.Domain.Abstractions;
using HrManagement.Infrastructure.Jobs;
using HrManagement.Infrastructure.Persistence;
using HrManagement.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace HrManagement.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton<IClock, SystemClock>();
        services.AddSingleton<IPasswordHasher, PasswordHasher>();
        services.AddSingleton<IJwtTokenService, JwtTokenService>();
        services.AddScoped<AuditSaveChangesInterceptor>();

        services.AddDbContext<AppDbContext>((sp, options) =>
        {
            var config = sp.GetRequiredService<IConfiguration>();
            var provider = (config["Database:Provider"] ?? "Sqlite").Trim();
            var connectionString = config.GetConnectionString("DefaultConnection")
                ?? "Data Source=hrmanagement.db";

            var auditInterceptor = sp.GetRequiredService<AuditSaveChangesInterceptor>();
            if (provider.Equals("Postgres", StringComparison.OrdinalIgnoreCase) ||
                provider.Equals("PostgreSQL", StringComparison.OrdinalIgnoreCase))
            {
                options.UseNpgsql(connectionString);
            }
            else
            {
                options.UseSqlite(connectionString);
            }

            options.AddInterceptors(auditInterceptor);
        });

        services.AddScoped<IAppDbContext>(sp => sp.GetRequiredService<AppDbContext>());
        services.AddScoped<INotificationDispatcher, SignalRNotificationDispatcher>();
        services.AddSingleton<IPayslipPdfGenerator, QuestPdfPayslipGenerator>();
        services.AddSingleton<IAttendanceExcelExporter, ClosedXmlAttendanceExporter>();
        services.AddSingleton<DailyCloseBackgroundService>();
        services.AddHostedService(sp => sp.GetRequiredService<DailyCloseBackgroundService>());

        return services;
    }
}
