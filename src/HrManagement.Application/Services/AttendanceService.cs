using HrManagement.Application.Abstractions;
using HrManagement.Application.Common;
using HrManagement.Application.DTOs;
using HrManagement.Domain.Abstractions;
using HrManagement.Domain.Calculators;
using HrManagement.Domain.Entities;
using HrManagement.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace HrManagement.Application.Services;

public sealed class AttendanceService(
    IAppDbContext db,
    ICurrentUserService currentUser,
    IClock clock,
    CompanySettings companySettings,
    INotificationDispatcher notifications)
{
    private bool GeofenceEnabled => companySettings.GeofenceEnabled;

    public async Task<AttendanceRecordDto> CheckInAsync(CheckInRequest request, CancellationToken ct = default)
    {
        var employeeId = currentUser.EmployeeId
            ?? throw new ForbiddenException("Only users linked to an employee profile can check in.");

        var employee = await db.Employees
            .Include(e => e.Shift)
            .Include(e => e.OfficeLocation)
            .FirstOrDefaultAsync(e => e.Id == employeeId && e.IsActive, ct)
            ?? throw new NotFoundException("Active employee profile not found.");

        var today = clock.CompanyToday;
        var nowUtc = clock.UtcNow;

        await EnsureCanCheckInOnDateAsync(employee, today, ct);
        ValidateGeofence(employee.OfficeLocation, request.Latitude, request.Longitude);

        if (await db.AttendanceRecords.AnyAsync(a => a.EmployeeId == employeeId && a.Date == today, ct))
            throw new ConflictException($"Already checked in for {today}.");

        var calc = AttendanceCalculator.Calculate(nowUtc, null, today, employee.Shift, clock.CompanyTimeZone);

        var record = new AttendanceRecord
        {
            EmployeeId = employeeId,
            Date = today,
            CheckInUtc = nowUtc,
            CheckInLatitude = request.Latitude,
            CheckInLongitude = request.Longitude,
            Status = calc.Status,
            IsLate = calc.IsLate,
            LateMinutes = calc.LateMinutes,
            EarlyLeaveMinutes = 0,
            OvertimeMinutes = 0,
            WorkedMinutes = 0,
            IsMissingCheckout = false,
            IsManualEntry = false,
            Notes = request.Notes?.Trim()
        };

        db.AttendanceRecords.Add(record);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            // Handle concurrent check-in race condition hitting unique index (EmployeeId, Date)
            throw new ConflictException($"Already checked in for {today}.");
        }

        if (calc.IsLate && employee.ManagerId.HasValue)
        {
            var managerUserId = await db.UserAccounts
                .Where(u => u.EmployeeId == employee.ManagerId.Value && u.IsActive)
                .Select(u => (Guid?)u.Id)
                .FirstOrDefaultAsync(ct);

            if (managerUserId.HasValue)
            {
                await notifications.SendAsync(
                    managerUserId.Value,
                    "Late Check-In Alert",
                    $"{employee.FullName} ({employee.EmployeeCode}) checked in {calc.LateMinutes} minutes late on {today}.",
                    "LateCheckIn",
                    record.Id.ToString(),
                    ct);
            }
        }

        record.Employee = employee;
        return MapDto(record);
    }

    public async Task<AttendanceRecordDto> CheckOutAsync(CheckOutRequest request, CancellationToken ct = default)
    {
        var employeeId = currentUser.EmployeeId
            ?? throw new ForbiddenException("Only users linked to an employee profile can check out.");

        var employee = await db.Employees
            .Include(e => e.Shift)
            .Include(e => e.OfficeLocation)
            .FirstOrDefaultAsync(e => e.Id == employeeId && e.IsActive, ct)
            ?? throw new NotFoundException("Active employee profile not found.");

        var today = clock.CompanyToday;
        var nowUtc = clock.UtcNow;

        var record = await db.AttendanceRecords
            .FirstOrDefaultAsync(a => a.EmployeeId == employeeId && a.Date == today, ct)
            ?? throw new BadRequestException("No check-in record found for today.");

        if (!record.CheckInUtc.HasValue)
            throw new BadRequestException("Cannot check out without a check-in.");

        if (record.CheckOutUtc.HasValue)
            throw new ConflictException("Already checked out for today.");

        ValidateGeofence(employee.OfficeLocation, request.Latitude, request.Longitude);

        var calc = AttendanceCalculator.Calculate(
            record.CheckInUtc.Value,
            nowUtc,
            today,
            employee.Shift,
            clock.CompanyTimeZone);

        record.CheckOutUtc = nowUtc;
        record.CheckOutLatitude = request.Latitude;
        record.CheckOutLongitude = request.Longitude;
        record.Status = calc.Status;
        record.IsLate = calc.IsLate;
        record.LateMinutes = calc.LateMinutes;
        record.EarlyLeaveMinutes = calc.EarlyLeaveMinutes;
        record.OvertimeMinutes = calc.OvertimeMinutes;
        record.WorkedMinutes = calc.WorkedMinutes;
        record.IsMissingCheckout = false;
        if (!string.IsNullOrWhiteSpace(request.Notes))
        {
            record.Notes = string.IsNullOrWhiteSpace(record.Notes)
                ? request.Notes.Trim()
                : $"{record.Notes} | {request.Notes.Trim()}";
        }

        await db.SaveChangesAsync(ct);
        record.Employee = employee;
        return MapDto(record);
    }

    public async Task<PagedResult<AttendanceRecordDto>> GetRecordsAsync(
        PaginationQuery paging,
        Guid? employeeId = null,
        DateOnly? fromDate = null,
        DateOnly? toDate = null,
        CancellationToken ct = default)
    {
        var role = currentUser.Role ?? throw new UnauthorizedException("Not authenticated.");
        var myEmpId = currentUser.EmployeeId;

        var query = db.AttendanceRecords
            .AsNoTracking()
            .Include(a => a.Employee)
            .AsQueryable();

        if (role == Role.Employee)
        {
            query = query.Where(a => a.EmployeeId == myEmpId);
        }
        else if (role == Role.Manager)
        {
            query = query.Where(a => a.EmployeeId == myEmpId || a.Employee.ManagerId == myEmpId);
        }

        if (employeeId.HasValue)
            query = query.Where(a => a.EmployeeId == employeeId.Value);

        if (fromDate.HasValue)
            query = query.Where(a => a.Date >= fromDate.Value);

        if (toDate.HasValue)
            query = query.Where(a => a.Date <= toDate.Value);

        query = query.OrderByDescending(a => a.Date).ThenBy(a => a.Employee.EmployeeCode);

        var total = await query.CountAsync(ct);
        var items = await query.Skip(paging.Skip).Take(paging.NormalizedPageSize)
            .Select(a => MapDto(a))
            .ToListAsync(ct);

        return new PagedResult<AttendanceRecordDto>(items, paging.NormalizedPage, paging.NormalizedPageSize, total);
    }

    public async Task<AttendanceRecordDto> CreateManualAsync(ManualAttendanceRequest request, CancellationToken ct = default)
    {
        var employee = await db.Employees
            .Include(e => e.Shift)
            .FirstOrDefaultAsync(e => e.Id == request.EmployeeId, ct)
            ?? throw new NotFoundException("Employee not found.");

        if (await db.AttendanceRecords.AnyAsync(a => a.EmployeeId == request.EmployeeId && a.Date == request.Date, ct))
            throw new ConflictException($"An attendance record already exists for {request.Date}.");

        AttendanceCalculationResult? calc = null;
        if (request.CheckInUtc.HasValue)
        {
            calc = AttendanceCalculator.Calculate(
                request.CheckInUtc.Value,
                request.CheckOutUtc,
                request.Date,
                employee.Shift,
                clock.CompanyTimeZone);
        }

        var record = new AttendanceRecord
        {
            EmployeeId = request.EmployeeId,
            Date = request.Date,
            CheckInUtc = request.CheckInUtc,
            CheckOutUtc = request.CheckOutUtc,
            Status = calc?.Status ?? request.Status,
            IsLate = calc?.IsLate ?? (request.Status == AttendanceStatus.Late),
            LateMinutes = calc?.LateMinutes ?? 0,
            EarlyLeaveMinutes = calc?.EarlyLeaveMinutes ?? 0,
            OvertimeMinutes = calc?.OvertimeMinutes ?? 0,
            WorkedMinutes = calc?.WorkedMinutes ?? 0,
            IsMissingCheckout = request.CheckInUtc.HasValue && !request.CheckOutUtc.HasValue,
            IsManualEntry = true,
            Notes = request.Notes?.Trim()
        };

        db.AttendanceRecords.Add(record);
        await db.SaveChangesAsync(ct);
        record.Employee = employee;
        return MapDto(record);
    }

    public async Task<AttendanceCorrectionDto> RequestCorrectionAsync(RequestCorrectionDto request, CancellationToken ct = default)
    {
        var employeeId = currentUser.EmployeeId
            ?? throw new ForbiddenException("Only employees can request attendance corrections.");

        var record = await db.AttendanceRecords
            .Include(a => a.Employee)
            .FirstOrDefaultAsync(a => a.Id == request.AttendanceRecordId, ct)
            ?? throw new NotFoundException("Attendance record not found.");

        if (record.EmployeeId != employeeId)
            throw new ForbiddenException("You can only request corrections for your own attendance records.");

        if (clock.CompanyToday.DayNumber - record.Date.DayNumber > 14)
            throw new BadRequestException("Attendance corrections can only be requested within 14 days.");

        var correction = new AttendanceCorrection
        {
            AttendanceRecordId = record.Id,
            EmployeeId = employeeId,
            RequestedCheckInUtc = request.RequestedCheckInUtc,
            RequestedCheckOutUtc = request.RequestedCheckOutUtc,
            Reason = request.Reason.Trim(),
            Status = CorrectionStatus.Pending
        };

        db.AttendanceCorrections.Add(correction);
        await db.SaveChangesAsync(ct);

        return new AttendanceCorrectionDto(
            correction.Id,
            correction.AttendanceRecordId,
            correction.EmployeeId,
            record.Employee.FullName,
            record.Date,
            correction.RequestedCheckInUtc,
            correction.RequestedCheckOutUtc,
            correction.Reason,
            correction.Status,
            null,
            null,
            null,
            null,
            correction.CreatedAtUtc);
    }

    public async Task<PagedResult<AttendanceCorrectionDto>> GetCorrectionsAsync(
        PaginationQuery paging,
        CorrectionStatus? status = null,
        CancellationToken ct = default)
    {
        var role = currentUser.Role ?? throw new UnauthorizedException("Not authenticated.");
        var myEmpId = currentUser.EmployeeId;

        var query = db.AttendanceCorrections
            .AsNoTracking()
            .Include(c => c.Employee)
            .Include(c => c.AttendanceRecord)
            .Include(c => c.ReviewedByEmployee)
            .AsQueryable();

        if (role == Role.Employee)
            query = query.Where(c => c.EmployeeId == myEmpId);
        else if (role == Role.Manager)
            query = query.Where(c => c.EmployeeId == myEmpId || c.Employee.ManagerId == myEmpId);

        if (status.HasValue)
            query = query.Where(c => c.Status == status.Value);

        query = query.OrderByDescending(c => c.CreatedAtUtc);

        var total = await query.CountAsync(ct);
        var items = await query.Skip(paging.Skip).Take(paging.NormalizedPageSize)
            .Select(c => new AttendanceCorrectionDto(
                c.Id,
                c.AttendanceRecordId,
                c.EmployeeId,
                c.Employee.FirstName + " " + c.Employee.LastName,
                c.AttendanceRecord.Date,
                c.RequestedCheckInUtc,
                c.RequestedCheckOutUtc,
                c.Reason,
                c.Status,
                c.ReviewedByEmployeeId,
                c.ReviewedByEmployee != null ? c.ReviewedByEmployee.FirstName + " " + c.ReviewedByEmployee.LastName : null,
                c.ReviewedAtUtc,
                c.ReviewNotes,
                c.CreatedAtUtc))
            .ToListAsync(ct);

        return new PagedResult<AttendanceCorrectionDto>(items, paging.NormalizedPage, paging.NormalizedPageSize, total);
    }

    public async Task<AttendanceCorrectionDto> ReviewCorrectionAsync(
        Guid correctionId,
        ReviewCorrectionDto request,
        CancellationToken ct = default)
    {
        var role = currentUser.Role ?? throw new UnauthorizedException("Not authenticated.");
        var reviewerEmpId = currentUser.EmployeeId;

        if (role == Role.Employee)
            throw new ForbiddenException("Employees cannot review attendance corrections.");

        var correction = await db.AttendanceCorrections
            .Include(c => c.Employee)
            .ThenInclude(e => e.Shift)
            .Include(c => c.AttendanceRecord)
            .FirstOrDefaultAsync(c => c.Id == correctionId, ct)
            ?? throw new NotFoundException("Attendance correction not found.");

        if (correction.EmployeeId == reviewerEmpId)
            throw new ForbiddenException("You cannot approve or reject your own correction request.");

        if (role == Role.Manager && correction.Employee.ManagerId != reviewerEmpId)
            throw new ForbiddenException("Managers can only review corrections for their direct reports.");

        if (correction.Status != CorrectionStatus.Pending)
            throw new BadRequestException("This correction request has already been reviewed.");

        correction.Status = request.Approve ? CorrectionStatus.Approved : CorrectionStatus.Rejected;
        correction.ReviewedByEmployeeId = reviewerEmpId;
        correction.ReviewedAtUtc = clock.UtcNow;
        correction.ReviewNotes = request.ReviewNotes?.Trim();

        if (request.Approve)
        {
            var record = correction.AttendanceRecord;
            if (correction.RequestedCheckInUtc.HasValue)
                record.CheckInUtc = correction.RequestedCheckInUtc.Value;
            if (correction.RequestedCheckOutUtc.HasValue)
                record.CheckOutUtc = correction.RequestedCheckOutUtc.Value;

            if (record.CheckInUtc.HasValue)
            {
                var calc = AttendanceCalculator.Calculate(
                    record.CheckInUtc.Value,
                    record.CheckOutUtc,
                    record.Date,
                    correction.Employee.Shift,
                    clock.CompanyTimeZone);

                record.Status = calc.Status;
                record.IsLate = calc.IsLate;
                record.LateMinutes = calc.LateMinutes;
                record.EarlyLeaveMinutes = calc.EarlyLeaveMinutes;
                record.OvertimeMinutes = calc.OvertimeMinutes;
                record.WorkedMinutes = calc.WorkedMinutes;
                record.IsMissingCheckout = !record.CheckOutUtc.HasValue;
            }
        }

        await db.SaveChangesAsync(ct);

        var empUserId = await db.UserAccounts
            .Where(u => u.EmployeeId == correction.EmployeeId)
            .Select(u => (Guid?)u.Id)
            .FirstOrDefaultAsync(ct);

        if (empUserId.HasValue)
        {
            await notifications.SendAsync(
                empUserId.Value,
                $"Attendance Correction {correction.Status}",
                $"Your attendance correction for {correction.AttendanceRecord.Date} was {correction.Status.ToString().ToLowerInvariant()}.",
                "CorrectionReviewed",
                correction.Id.ToString(),
                ct);
        }

        return new AttendanceCorrectionDto(
            correction.Id,
            correction.AttendanceRecordId,
            correction.EmployeeId,
            correction.Employee.FullName,
            correction.AttendanceRecord.Date,
            correction.RequestedCheckInUtc,
            correction.RequestedCheckOutUtc,
            correction.Reason,
            correction.Status,
            correction.ReviewedByEmployeeId,
            null,
            correction.ReviewedAtUtc,
            correction.ReviewNotes,
            correction.CreatedAtUtc);
    }

    private async Task EnsureCanCheckInOnDateAsync(Employee employee, DateOnly date, CancellationToken ct)
    {
        var holidays = (await db.Holidays.AsNoTracking()
            .Where(h => h.Date == date)
            .Select(h => h.Date)
            .ToListAsync(ct)).ToHashSet();

        if (holidays.Contains(date))
            throw new BadRequestException($"Check-in is blocked on holiday ({date}).");

        if (!WorkingDayHelper.IsWorkingDay(date, employee.Shift.WorkingDays, holidays))
            throw new BadRequestException($"Check-in is blocked on non-working day ({date.DayOfWeek}).");

        var onFullDayLeave = await db.LeaveRequests.AnyAsync(
            l => l.EmployeeId == employee.Id &&
                 l.Status == LeaveStatus.Approved &&
                 !l.IsHalfDay &&
                 l.StartDate <= date &&
                 l.EndDate >= date,
            ct);

        if (onFullDayLeave)
            throw new BadRequestException($"Check-in is blocked on approved leave day ({date}).");
    }

    private void ValidateGeofence(OfficeLocation? office, double? lat, double? lon)
    {
        if (!GeofenceEnabled || office is null || !office.IsActive)
            return;

        if (!lat.HasValue || !lon.HasValue)
            throw new BadRequestException("GPS coordinates (latitude and longitude) are required for geofenced attendance.");

        if (!GeoMath.IsWithinRadius(lat.Value, lon.Value, office.Latitude, office.Longitude, office.RadiusMeters))
            throw new BadRequestException($"You are outside the allowed radius ({office.RadiusMeters}m) of {office.Name}.");
    }

    private static AttendanceRecordDto MapDto(AttendanceRecord a) => new(
        a.Id,
        a.EmployeeId,
        a.Employee?.EmployeeCode ?? string.Empty,
        a.Employee?.FullName ?? string.Empty,
        a.Date,
        a.CheckInUtc,
        a.CheckOutUtc,
        a.Status,
        a.IsLate,
        a.LateMinutes,
        a.EarlyLeaveMinutes,
        a.OvertimeMinutes,
        a.WorkedMinutes,
        a.IsMissingCheckout,
        a.IsManualEntry,
        a.Notes);
}
