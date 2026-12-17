using FluentAssertions;
using HrManagement.Application.Common;
using HrManagement.Application.DTOs;
using HrManagement.Application.Services;
using HrManagement.Domain.Entities;
using HrManagement.Domain.Enums;
using HrManagement.Infrastructure.Persistence;
using HrManagement.Tests.TestHelpers;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace HrManagement.Tests.Service;

public sealed class LeaveAndCorrectionServiceTests : IDisposable
{
    private readonly SqliteConnection _conn;
    private readonly AppDbContext _db;
    private readonly FakeClock _clock;
    private readonly FakeCurrentUserService _currentUser;
    private readonly NoOpNotificationDispatcher _notifications;

    private readonly Employee _manager;
    private readonly Employee _employee;
    private readonly LeaveType _annual;

    public LeaveAndCorrectionServiceTests()
    {
        _conn = new SqliteConnection("DataSource=:memory:");
        _conn.Open();

        _clock = new FakeClock(DateTime.UtcNow);
        _clock.SetCompanyLocal(new DateOnly(2026, 12, 9), new TimeOnly(9, 0)); // Wednesday
        _currentUser = new FakeCurrentUserService();
        _notifications = new NoOpNotificationDispatcher();

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_conn)
            .Options;

        _db = new AppDbContext(options);
        _db.Database.EnsureCreated();

        var dept = new Department { Name = "Engineering", Code = "ENG" };
        var shift = new Shift
        {
            Name = "Day",
            StartTime = new TimeOnly(9, 0),
            EndTime = new TimeOnly(17, 0),
            GraceMinutes = 15,
            WorkingDays = WorkingDayMask.DefaultSunThu
        };
        _db.Departments.Add(dept);
        _db.Shifts.Add(shift);

        _manager = new Employee
        {
            EmployeeCode = "MGR1",
            FirstName = "Tariq",
            LastName = "Hasan",
            Email = "mgr@test.local",
            Designation = "Manager",
            DepartmentId = dept.Id,
            ShiftId = shift.Id,
            JoinDate = new DateOnly(2025, 1, 1),
            BaseSalary = 100000,
            Allowances = 10000
        };
        _db.Employees.Add(_manager);

        _employee = new Employee
        {
            EmployeeCode = "EMP1",
            FirstName = "Samiul",
            LastName = "Islam",
            Email = "emp@test.local",
            Designation = "Engineer",
            DepartmentId = dept.Id,
            ManagerId = _manager.Id,
            ShiftId = shift.Id,
            JoinDate = new DateOnly(2025, 1, 1),
            BaseSalary = 60000,
            Allowances = 5000
        };
        _db.Employees.Add(_employee);

        _annual = new LeaveType
        {
            Name = "Annual Leave",
            Code = "ANNUAL",
            AnnualEntitlementDays = 10,
            IsPaid = true,
            CarryForwardLimit = 5
        };
        _db.LeaveTypes.Add(_annual);

        _db.LeaveBalances.Add(new LeaveBalance
        {
            EmployeeId = _employee.Id,
            LeaveTypeId = _annual.Id,
            Year = 2026,
            EntitledDays = 10m,
            CarriedForwardDays = 0m,
            UsedDays = 0m
        });

        _db.SaveChanges();
    }

    private LeaveService CreateLeaveService() => new(_db, _currentUser, _clock, _notifications);
    private AttendanceService CreateAttendanceService() => new(_db, _currentUser, _clock, new CompanySettings(), _notifications);

    private void ActAs(Employee emp, Role role)
    {
        _currentUser.UserId = Guid.NewGuid();
        _currentUser.EmployeeId = emp.Id;
        _currentUser.Email = emp.Email;
        _currentUser.Role = role;
    }

    [Fact]
    public async Task CreateLeaveRequest_Overlapping_ThrowsConflict()
    {
        ActAs(_employee, Role.Employee);
        var svc = CreateLeaveService();

        await svc.CreateRequestAsync(new CreateLeaveRequestDto(
            _annual.Id, new DateOnly(2026, 12, 14), new DateOnly(2026, 12, 15), false, "Trip"));

        var act = () => svc.CreateRequestAsync(new CreateLeaveRequestDto(
            _annual.Id, new DateOnly(2026, 12, 15), new DateOnly(2026, 12, 16), false, "Overlap"));

        await act.Should().ThrowAsync<ConflictException>();
    }

    [Fact]
    public async Task CreateLeaveRequest_InsufficientBalanceConsideringPending_ThrowsBadRequest()
    {
        ActAs(_employee, Role.Employee);
        var svc = CreateLeaveService();

        // 8 working days pending (leaves 2 remaining)
        await svc.CreateRequestAsync(new CreateLeaveRequestDto(
            _annual.Id, new DateOnly(2026, 12, 13), new DateOnly(2026, 12, 23), false, "Long leave"));

        // Request 3 more days -> should fail because 10 - 8 = 2 < 3
        var act = () => svc.CreateRequestAsync(new CreateLeaveRequestDto(
            _annual.Id, new DateOnly(2026, 12, 27), new DateOnly(2026, 12, 29), false, "Extra"));

        await act.Should().ThrowAsync<BadRequestException>().WithMessage("*Insufficient leave balance*");
    }

    [Fact]
    public async Task ReviewLeaveRequest_ManagerOver5Days_ThrowsForbidden()
    {
        ActAs(_employee, Role.Employee);
        var svc = CreateLeaveService();

        // Sun Dec 13 to Mon Dec 21 = 7 working days (Sun-Thu + Sun-Mon)
        var req = await svc.CreateRequestAsync(new CreateLeaveRequestDto(
            _annual.Id, new DateOnly(2026, 12, 13), new DateOnly(2026, 12, 21), false, "Vacation"));

        ActAs(_manager, Role.Manager);
        var act = () => svc.ReviewRequestAsync(req.Id, new ReviewLeaveRequestDto(true, "Ok"));

        await act.Should().ThrowAsync<ForbiddenException>().WithMessage("*up to 5 days*");
    }

    [Fact]
    public async Task ReviewLeaveRequest_SelfApproval_ThrowsForbidden()
    {
        ActAs(_manager, Role.Manager);
        _db.LeaveBalances.Add(new LeaveBalance
        {
            EmployeeId = _manager.Id,
            LeaveTypeId = _annual.Id,
            Year = 2026,
            EntitledDays = 10m
        });
        await _db.SaveChangesAsync();

        var svc = CreateLeaveService();
        var req = await svc.CreateRequestAsync(new CreateLeaveRequestDto(
            _annual.Id, new DateOnly(2026, 12, 14), new DateOnly(2026, 12, 14), false, "Self"));

        var act = () => svc.ReviewRequestAsync(req.Id, new ReviewLeaveRequestDto(true, "Self approve"));
        await act.Should().ThrowAsync<ForbiddenException>().WithMessage("*own leave request*");
    }

    [Fact]
    public async Task ReviewCorrection_SelfApprovalBlocked_AndManagerApprovalRecalculatesRecord()
    {
        var date = new DateOnly(2026, 12, 8);
        var record = new AttendanceRecord
        {
            EmployeeId = _employee.Id,
            Date = date,
            CheckInUtc = _clock.ToUtc(date, new TimeOnly(9, 45)), // Late 45 min
            CheckOutUtc = _clock.ToUtc(date, new TimeOnly(17, 0)),
            Status = AttendanceStatus.Late,
            IsLate = true,
            LateMinutes = 45,
            WorkedMinutes = 435
        };
        _db.AttendanceRecords.Add(record);
        await _db.SaveChangesAsync();

        ActAs(_employee, Role.Employee);
        var svc = CreateAttendanceService();
        var corr = await svc.RequestCorrectionAsync(new RequestCorrectionDto(
            record.Id,
            _clock.ToUtc(date, new TimeOnly(9, 0)),
            _clock.ToUtc(date, new TimeOnly(18, 0)), // 60 min overtime
            "Forgot badge"));

        // Self-review blocked
        ActAs(_employee, Role.Manager);
        var selfAct = () => svc.ReviewCorrectionAsync(corr.Id, new ReviewCorrectionDto(true, null));
        await selfAct.Should().ThrowAsync<ForbiddenException>();

        // Manager approves -> recalculates record
        ActAs(_manager, Role.Manager);
        var reviewed = await svc.ReviewCorrectionAsync(corr.Id, new ReviewCorrectionDto(true, "Approved"));
        reviewed.Status.Should().Be(CorrectionStatus.Approved);

        var updated = await _db.AttendanceRecords.FirstAsync(a => a.Id == record.Id);
        updated.Status.Should().Be(AttendanceStatus.Present);
        updated.IsLate.Should().BeFalse();
        updated.LateMinutes.Should().Be(0);
        updated.OvertimeMinutes.Should().Be(60);
    }

    public void Dispose()
    {
        _db.Dispose();
        _conn.Dispose();
    }
}
