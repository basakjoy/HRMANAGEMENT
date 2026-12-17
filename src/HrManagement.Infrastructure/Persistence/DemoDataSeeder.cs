using HrManagement.Application.Abstractions;
using HrManagement.Domain.Abstractions;
using HrManagement.Domain.Calculators;
using HrManagement.Domain.Entities;
using HrManagement.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace HrManagement.Infrastructure.Persistence;

public static class DemoDataSeeder
{
    public static async Task SeedAsync(
        AppDbContext db,
        IPasswordHasher passwordHasher,
        IClock clock,
        CancellationToken ct = default)
    {
        if (await db.UserAccounts.AnyAsync(ct))
            return;

        var prevAudit = db.DisableAudit;
        db.DisableAudit = true;

        try
        {
            var today = clock.CompanyToday;
            var year = today.Year;
            var demoPasswordHash = passwordHasher.Hash("Demo@12345");

            // 1. Departments (3)
            var eng = new Department { Name = "Engineering", Code = "ENG", Description = "Software Engineering" };
            var hrDept = new Department { Name = "Human Resources", Code = "HR", Description = "People & Culture" };
            var ops = new Department { Name = "Operations", Code = "OPS", Description = "Business Operations" };
            db.Departments.AddRange(eng, hrDept, ops);

            // 2. Shift (default Sun-Thu)
            var regularShift = new Shift
            {
                Name = "Regular Day Shift",
                StartTime = new TimeOnly(9, 0),
                EndTime = new TimeOnly(17, 0),
                GraceMinutes = 15,
                WorkingDays = WorkingDayMask.DefaultSunThu
            };
            db.Shifts.Add(regularShift);

            // 3. Office Location (Dhaka)
            var dhakaOffice = new OfficeLocation
            {
                Name = "Dhaka HQ",
                Latitude = 23.7949,
                Longitude = 90.4143,
                RadiusMeters = 250
            };
            db.OfficeLocations.Add(dhakaOffice);

            // 4. Bangladesh Fixed-Date Holidays
            var holidays = new List<Holiday>
            {
                new() { Name = "International Mother Language Day", Date = new DateOnly(year, 2, 21) },
                new() { Name = "Independence Day", Date = new DateOnly(year, 3, 26) },
                new() { Name = "Pohela Boishakh", Date = new DateOnly(year, 4, 14) },
                new() { Name = "May Day", Date = new DateOnly(year, 5, 1) },
                new() { Name = "Victory Day", Date = new DateOnly(year, 12, 16) },
                new() { Name = "Christmas Day", Date = new DateOnly(year, 12, 25) }
            };
            db.Holidays.AddRange(holidays);
            var holidayDates = holidays.Select(h => h.Date).ToHashSet();

            // 5. Leave Types
            var annualLeave = new LeaveType { Name = "Annual Leave", Code = "ANNUAL", AnnualEntitlementDays = 14, IsPaid = true, CarryForwardLimit = 5 };
            var sickLeave = new LeaveType { Name = "Sick Leave", Code = "SICK", AnnualEntitlementDays = 10, IsPaid = true, CarryForwardLimit = 0 };
            var casualLeave = new LeaveType { Name = "Casual Leave", Code = "CASUAL", AnnualEntitlementDays = 10, IsPaid = true, CarryForwardLimit = 0 };
            var unpaidLeave = new LeaveType { Name = "Unpaid Leave", Code = "UNPAID", AnnualEntitlementDays = 30, IsPaid = false, CarryForwardLimit = 0 };
            var leaveTypes = new[] { annualLeave, sickLeave, casualLeave, unpaidLeave };
            db.LeaveTypes.AddRange(leaveTypes);

            // 6. 12 Employees + UserAccounts
            var joinOld = new DateOnly(year - 1, 1, 15);
            var adminEmp = CreateEmp("EMP001", "Arif", "Rahman", "admin@demo.local", "System Administrator", ops, regularShift, dhakaOffice, joinOld, 120000m, 20000m, null);
            var hrEmp = CreateEmp("EMP002", "Nadia", "Karim", "hr@demo.local", "HR Lead", hrDept, regularShift, dhakaOffice, joinOld, 95000m, 15000m, adminEmp.Id);
            var mgrEmp = CreateEmp("EMP003", "Tariq", "Hasan", "manager@demo.local", "Engineering Manager", eng, regularShift, dhakaOffice, joinOld, 110000m, 18000m, adminEmp.Id);
            var opsMgrEmp = CreateEmp("EMP005", "Farhana", "Yasmin", "ops.manager@demo.local", "Operations Manager", ops, regularShift, dhakaOffice, joinOld, 98000m, 15000m, adminEmp.Id);

            var empMain = CreateEmp("EMP004", "Samiul", "Islam", "employee@demo.local", "Software Engineer", eng, regularShift, dhakaOffice, joinOld, 70000m, 10000m, mgrEmp.Id);
            var emp6 = CreateEmp("EMP006", "Meher", "Afroz", "meher@demo.local", "Senior Engineer", eng, regularShift, dhakaOffice, joinOld, 85000m, 12000m, mgrEmp.Id);
            var emp7 = CreateEmp("EMP007", "Rakib", "Hossain", "rakib@demo.local", "QA Engineer", eng, regularShift, dhakaOffice, joinOld, 60000m, 8000m, mgrEmp.Id);
            var emp8 = CreateEmp("EMP008", "Tasnim", "Chowdhury", "tasnim@demo.local", "Frontend Engineer", eng, regularShift, dhakaOffice, new DateOnly(year, 7, 1), 65000m, 9000m, mgrEmp.Id);
            var emp9 = CreateEmp("EMP009", "Zayed", "Ahmed", "zayed@demo.local", "HR Specialist", hrDept, regularShift, dhakaOffice, joinOld, 55000m, 7000m, hrEmp.Id);
            var emp10 = CreateEmp("EMP010", "Maliha", "Sultana", "maliha@demo.local", "Recruiter", hrDept, regularShift, dhakaOffice, joinOld, 52000m, 7000m, hrEmp.Id);
            var emp11 = CreateEmp("EMP011", "Imran", "Kabir", "imran@demo.local", "Operations Analyst", ops, regularShift, dhakaOffice, joinOld, 58000m, 8000m, opsMgrEmp.Id);
            var emp12 = CreateEmp("EMP012", "Nusrat", "Jahan", "nusrat@demo.local", "Logistics Coordinator", ops, regularShift, dhakaOffice, joinOld, 54000m, 7000m, opsMgrEmp.Id);

            var employees = new[] { adminEmp, hrEmp, mgrEmp, empMain, opsMgrEmp, emp6, emp7, emp8, emp9, emp10, emp11, emp12 };
            db.Employees.AddRange(employees);

            var users = new[]
            {
                CreateUser(adminEmp, Role.Admin, demoPasswordHash),
                CreateUser(hrEmp, Role.HR, demoPasswordHash),
                CreateUser(mgrEmp, Role.Manager, demoPasswordHash),
                CreateUser(opsMgrEmp, Role.Manager, demoPasswordHash),
                CreateUser(empMain, Role.Employee, demoPasswordHash),
                CreateUser(emp6, Role.Employee, demoPasswordHash),
                CreateUser(emp7, Role.Employee, demoPasswordHash),
                CreateUser(emp8, Role.Employee, demoPasswordHash),
                CreateUser(emp9, Role.Employee, demoPasswordHash),
                CreateUser(emp10, Role.Employee, demoPasswordHash),
                CreateUser(emp11, Role.Employee, demoPasswordHash),
                CreateUser(emp12, Role.Employee, demoPasswordHash)
            };
            db.UserAccounts.AddRange(users);

            // 7. Leave Balances for current year
            foreach (var emp in employees)
            {
                foreach (var lt in leaveTypes)
                {
                    var entitled = LeaveEntitlementCalculator.CalculateAnnualEntitlement(lt.AnnualEntitlementDays, emp.JoinDate, year);
                    db.LeaveBalances.Add(new LeaveBalance
                    {
                        EmployeeId = emp.Id,
                        LeaveTypeId = lt.Id,
                        Year = year,
                        EntitledDays = entitled,
                        CarriedForwardDays = lt.Code == "ANNUAL" && emp.JoinDate.Year < year ? 2m : 0m,
                        UsedDays = 0m
                    });
                }
            }

            // 8. 75 days of realistic attendance history (up to yesterday)
            var rng = new Random(42);
            AttendanceRecord? sampleRecordForCorrection = null;

            for (var offset = 75; offset >= 1; offset--)
            {
                var date = today.AddDays(-offset);
                if (!WorkingDayHelper.IsWorkingDay(date, regularShift.WorkingDays, holidayDates))
                    continue;

                foreach (var emp in employees)
                {
                    if (date < emp.JoinDate)
                        continue;

                    var roll = rng.Next(100);
                    if (roll < 4)
                    {
                        db.AttendanceRecords.Add(new AttendanceRecord
                        {
                            EmployeeId = emp.Id,
                            Date = date,
                            Status = AttendanceStatus.Absent,
                            Notes = "Unplanned absence"
                        });
                        continue;
                    }

                    TimeOnly inTime;
                    TimeOnly outTime;
                    if (roll < 14) // Late
                    {
                        inTime = new TimeOnly(9, rng.Next(20, 48));
                        outTime = new TimeOnly(17, rng.Next(0, 20));
                    }
                    else if (roll < 18) // HalfDay
                    {
                        inTime = new TimeOnly(9, rng.Next(0, 10));
                        outTime = new TimeOnly(12, rng.Next(15, 45));
                    }
                    else if (roll < 28) // Overtime
                    {
                        inTime = new TimeOnly(8, rng.Next(50, 59));
                        outTime = new TimeOnly(18, rng.Next(10, 55));
                    }
                    else // On time
                    {
                        inTime = new TimeOnly(8, rng.Next(50, 59));
                        outTime = new TimeOnly(17, rng.Next(0, 20));
                    }

                    var inUtc = clock.ToUtc(date, inTime);
                    var outUtc = clock.ToUtc(date, outTime);
                    var calc = AttendanceCalculator.Calculate(inUtc, outUtc, date, regularShift, clock.CompanyTimeZone);

                    var rec = new AttendanceRecord
                    {
                        EmployeeId = emp.Id,
                        Date = date,
                        CheckInUtc = inUtc,
                        CheckOutUtc = outUtc,
                        Status = calc.Status,
                        IsLate = calc.IsLate,
                        LateMinutes = calc.LateMinutes,
                        EarlyLeaveMinutes = calc.EarlyLeaveMinutes,
                        OvertimeMinutes = calc.OvertimeMinutes,
                        WorkedMinutes = calc.WorkedMinutes,
                        IsMissingCheckout = false
                    };
                    db.AttendanceRecords.Add(rec);

                    if (emp.Id == empMain.Id && offset <= 5)
                        sampleRecordForCorrection = rec;
                }
            }

            // 9. Sample Leave Requests (approved in the past + pending in future)
            var pastLeaveDate = FindRecentWorkingDay(today.AddDays(-20), regularShift.WorkingDays, holidayDates);
            db.LeaveRequests.Add(new LeaveRequest
            {
                EmployeeId = emp6.Id,
                LeaveTypeId = annualLeave.Id,
                StartDate = pastLeaveDate,
                EndDate = pastLeaveDate,
                IsHalfDay = false,
                TotalDays = 1m,
                Reason = "Family errand",
                Status = LeaveStatus.Approved,
                ReviewedByEmployeeId = mgrEmp.Id,
                ReviewedAtUtc = clock.UtcNow.AddDays(-22)
            });

            var futureLeaveDate = FindNextWorkingDay(today.AddDays(10), regularShift.WorkingDays, holidayDates);
            db.LeaveRequests.Add(new LeaveRequest
            {
                EmployeeId = empMain.Id,
                LeaveTypeId = casualLeave.Id,
                StartDate = futureLeaveDate,
                EndDate = futureLeaveDate,
                IsHalfDay = false,
                TotalDays = 1m,
                Reason = "Personal appointment",
                Status = LeaveStatus.Pending
            });

            // 10. Pending Attendance Correction
            if (sampleRecordForCorrection is not null)
            {
                db.AttendanceCorrections.Add(new AttendanceCorrection
                {
                    AttendanceRecordId = sampleRecordForCorrection.Id,
                    EmployeeId = empMain.Id,
                    RequestedCheckInUtc = clock.ToUtc(sampleRecordForCorrection.Date, new TimeOnly(9, 0)),
                    RequestedCheckOutUtc = sampleRecordForCorrection.CheckOutUtc,
                    Reason = "Biometric scanner delayed check-in",
                    Status = CorrectionStatus.Pending
                });
            }

            await db.SaveChangesAsync(ct);
        }
        finally
        {
            db.DisableAudit = prevAudit;
        }
    }

    private static Employee CreateEmp(
        string code,
        string first,
        string last,
        string email,
        string designation,
        Department dept,
        Shift shift,
        OfficeLocation loc,
        DateOnly joinDate,
        decimal baseSalary,
        decimal allowances,
        Guid? managerId) => new()
    {
        EmployeeCode = code,
        FirstName = first,
        LastName = last,
        Email = email,
        Designation = designation,
        DepartmentId = dept.Id,
        ShiftId = shift.Id,
        OfficeLocationId = loc.Id,
        JoinDate = joinDate,
        BaseSalary = baseSalary,
        Allowances = allowances,
        ManagerId = managerId,
        IsActive = true
    };

    private static UserAccount CreateUser(Employee emp, Role role, string passwordHash) => new()
    {
        Email = emp.Email,
        PasswordHash = passwordHash,
        Role = role,
        IsActive = true,
        EmployeeId = emp.Id
    };

    private static DateOnly FindRecentWorkingDay(DateOnly start, WorkingDayMask mask, IReadOnlySet<DateOnly> holidays)
    {
        var d = start;
        while (!WorkingDayHelper.IsWorkingDay(d, mask, holidays))
            d = d.AddDays(-1);
        return d;
    }

    private static DateOnly FindNextWorkingDay(DateOnly start, WorkingDayMask mask, IReadOnlySet<DateOnly> holidays)
    {
        var d = start;
        while (!WorkingDayHelper.IsWorkingDay(d, mask, holidays))
            d = d.AddDays(1);
        return d;
    }
}
