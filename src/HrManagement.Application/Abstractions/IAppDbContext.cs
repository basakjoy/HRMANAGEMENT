using HrManagement.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace HrManagement.Application.Abstractions;

public interface IAppDbContext
{
    DbSet<UserAccount> UserAccounts { get; }
    DbSet<RefreshToken> RefreshTokens { get; }
    DbSet<Department> Departments { get; }
    DbSet<Shift> Shifts { get; }
    DbSet<OfficeLocation> OfficeLocations { get; }
    DbSet<Holiday> Holidays { get; }
    DbSet<Employee> Employees { get; }
    DbSet<AttendanceRecord> AttendanceRecords { get; }
    DbSet<AttendanceCorrection> AttendanceCorrections { get; }
    DbSet<LeaveType> LeaveTypes { get; }
    DbSet<LeaveBalance> LeaveBalances { get; }
    DbSet<LeaveRequest> LeaveRequests { get; }
    DbSet<PayrollRun> PayrollRuns { get; }
    DbSet<Payslip> Payslips { get; }
    DbSet<Notification> Notifications { get; }
    DbSet<AuditLog> AuditLogs { get; }

    bool DisableAudit { get; set; }
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
