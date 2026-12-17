using HrManagement.Application.Abstractions;
using HrManagement.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace HrManagement.Infrastructure.Persistence;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options)
    : DbContext(options), IAppDbContext
{
    public bool DisableAudit { get; set; }

    public DbSet<UserAccount> UserAccounts => Set<UserAccount>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<Department> Departments => Set<Department>();
    public DbSet<Shift> Shifts => Set<Shift>();
    public DbSet<OfficeLocation> OfficeLocations => Set<OfficeLocation>();
    public DbSet<Holiday> Holidays => Set<Holiday>();
    public DbSet<Employee> Employees => Set<Employee>();
    public DbSet<AttendanceRecord> AttendanceRecords => Set<AttendanceRecord>();
    public DbSet<AttendanceCorrection> AttendanceCorrections => Set<AttendanceCorrection>();
    public DbSet<LeaveType> LeaveTypes => Set<LeaveType>();
    public DbSet<LeaveBalance> LeaveBalances => Set<LeaveBalance>();
    public DbSet<LeaveRequest> LeaveRequests => Set<LeaveRequest>();
    public DbSet<PayrollRun> PayrollRuns => Set<PayrollRun>();
    public DbSet<Payslip> Payslips => Set<Payslip>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<UserAccount>(b =>
        {
            b.HasIndex(u => u.Email).IsUnique();
            b.Property(u => u.Email).HasMaxLength(200);
            b.HasOne(u => u.Employee)
                .WithOne(e => e.UserAccount)
                .HasForeignKey<UserAccount>(u => u.EmployeeId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<RefreshToken>(b =>
        {
            b.HasIndex(rt => rt.TokenHash).IsUnique();
            b.HasOne(rt => rt.UserAccount)
                .WithMany(u => u.RefreshTokens)
                .HasForeignKey(rt => rt.UserAccountId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Department>(b =>
        {
            b.HasIndex(d => d.Name).IsUnique();
            b.HasIndex(d => d.Code).IsUnique();
        });

        modelBuilder.Entity<Holiday>(b =>
        {
            b.HasIndex(h => h.Date).IsUnique();
        });

        modelBuilder.Entity<Employee>(b =>
        {
            b.HasIndex(e => e.EmployeeCode).IsUnique();
            b.HasIndex(e => e.Email).IsUnique();
            b.Property(e => e.BaseSalary).HasPrecision(18, 2);
            b.Property(e => e.Allowances).HasPrecision(18, 2);

            b.HasOne(e => e.Manager)
                .WithMany(m => m.DirectReports)
                .HasForeignKey(e => e.ManagerId)
                .OnDelete(DeleteBehavior.Restrict);

            b.HasOne(e => e.Department)
                .WithMany(d => d.Employees)
                .HasForeignKey(e => e.DepartmentId)
                .OnDelete(DeleteBehavior.Restrict);

            b.HasOne(e => e.Shift)
                .WithMany(s => s.Employees)
                .HasForeignKey(e => e.ShiftId)
                .OnDelete(DeleteBehavior.Restrict);

            b.HasOne(e => e.OfficeLocation)
                .WithMany()
                .HasForeignKey(e => e.OfficeLocationId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<AttendanceRecord>(b =>
        {
            b.HasIndex(a => new { a.EmployeeId, a.Date }).IsUnique();
            b.HasOne(a => a.Employee)
                .WithMany()
                .HasForeignKey(a => a.EmployeeId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<AttendanceCorrection>(b =>
        {
            b.HasOne(c => c.AttendanceRecord)
                .WithMany()
                .HasForeignKey(c => c.AttendanceRecordId)
                .OnDelete(DeleteBehavior.Cascade);
            b.HasOne(c => c.Employee)
                .WithMany()
                .HasForeignKey(c => c.EmployeeId)
                .OnDelete(DeleteBehavior.Restrict);
            b.HasOne(c => c.ReviewedByEmployee)
                .WithMany()
                .HasForeignKey(c => c.ReviewedByEmployeeId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<LeaveType>(b =>
        {
            b.HasIndex(lt => lt.Code).IsUnique();
            b.HasIndex(lt => lt.Name).IsUnique();
        });

        modelBuilder.Entity<LeaveBalance>(b =>
        {
            b.HasIndex(lb => new { lb.EmployeeId, lb.LeaveTypeId, lb.Year }).IsUnique();
            b.Property(lb => lb.EntitledDays).HasPrecision(6, 2);
            b.Property(lb => lb.CarriedForwardDays).HasPrecision(6, 2);
            b.Property(lb => lb.UsedDays).HasPrecision(6, 2);
            b.Ignore(lb => lb.RemainingDays);
        });

        modelBuilder.Entity<LeaveRequest>(b =>
        {
            b.Property(lr => lr.TotalDays).HasPrecision(6, 2);
            b.HasOne(lr => lr.Employee)
                .WithMany()
                .HasForeignKey(lr => lr.EmployeeId)
                .OnDelete(DeleteBehavior.Restrict);
            b.HasOne(lr => lr.ReviewedByEmployee)
                .WithMany()
                .HasForeignKey(lr => lr.ReviewedByEmployeeId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<PayrollRun>(b =>
        {
            b.HasIndex(p => new { p.Year, p.Month }).IsUnique();
        });

        modelBuilder.Entity<Payslip>(b =>
        {
            b.HasIndex(p => new { p.PayrollRunId, p.EmployeeId }).IsUnique();
            b.Property(p => p.UnpaidLeaveDays).HasPrecision(6, 2);
            b.Property(p => p.OvertimeHours).HasPrecision(8, 2);
            b.Property(p => p.BaseSalary).HasPrecision(18, 2);
            b.Property(p => p.Allowances).HasPrecision(18, 2);
            b.Property(p => p.ProRatedBase).HasPrecision(18, 2);
            b.Property(p => p.ProRatedAllowances).HasPrecision(18, 2);
            b.Property(p => p.OvertimePay).HasPrecision(18, 2);
            b.Property(p => p.GrossPay).HasPrecision(18, 2);
            b.Property(p => p.AbsentDeduction).HasPrecision(18, 2);
            b.Property(p => p.UnpaidLeaveDeduction).HasPrecision(18, 2);
            b.Property(p => p.LateDeduction).HasPrecision(18, 2);
            b.Property(p => p.TotalDeductions).HasPrecision(18, 2);
            b.Property(p => p.NetPay).HasPrecision(18, 2);
        });

        modelBuilder.Entity<Notification>(b =>
        {
            b.HasIndex(n => new { n.UserAccountId, n.IsRead });
        });

        modelBuilder.Entity<AuditLog>(b =>
        {
            b.HasIndex(a => a.TimestampUtc);
            b.HasIndex(a => a.EntityName);
        });

        // Store all enums as strings and read all DateTime values back as UTC
        var utcDateTimeConverter = new ValueConverter<DateTime, DateTime>(
            v => v.Kind == DateTimeKind.Utc ? v : v.ToUniversalTime(),
            v => DateTime.SpecifyKind(v, DateTimeKind.Utc));

        var nullableUtcDateTimeConverter = new ValueConverter<DateTime?, DateTime?>(
            v => v.HasValue ? (v.Value.Kind == DateTimeKind.Utc ? v.Value : v.Value.ToUniversalTime()) : v,
            v => v.HasValue ? DateTime.SpecifyKind(v.Value, DateTimeKind.Utc) : v);

        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            foreach (var property in entityType.GetProperties())
            {
                if (property.ClrType == typeof(DateTime))
                {
                    property.SetValueConverter(utcDateTimeConverter);
                }
                else if (property.ClrType == typeof(DateTime?))
                {
                    property.SetValueConverter(nullableUtcDateTimeConverter);
                }
                else if (property.ClrType.IsEnum || (Nullable.GetUnderlyingType(property.ClrType)?.IsEnum == true))
                {
                    var enumType = Nullable.GetUnderlyingType(property.ClrType) ?? property.ClrType;
                    var converterType = typeof(EnumToStringConverter<>).MakeGenericType(enumType);
                    var converter = (ValueConverter)Activator.CreateInstance(converterType)!;
                    property.SetValueConverter(converter);
                }
            }
        }
    }
}
