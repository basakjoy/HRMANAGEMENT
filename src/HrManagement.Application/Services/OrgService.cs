using HrManagement.Application.Abstractions;
using HrManagement.Application.Common;
using HrManagement.Application.DTOs;
using HrManagement.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace HrManagement.Application.Services;

public sealed class OrgService(IAppDbContext db)
{
    public async Task<PagedResult<DepartmentDto>> GetDepartmentsAsync(PaginationQuery paging, CancellationToken ct = default)
    {
        var query = db.Departments.AsNoTracking().OrderBy(d => d.Name);
        var total = await query.CountAsync(ct);
        var items = await query.Skip(paging.Skip).Take(paging.NormalizedPageSize)
            .Select(d => new DepartmentDto(d.Id, d.Name, d.Code, d.Description, d.IsActive))
            .ToListAsync(ct);
        return new PagedResult<DepartmentDto>(items, paging.NormalizedPage, paging.NormalizedPageSize, total);
    }

    public async Task<DepartmentDto> CreateDepartmentAsync(CreateDepartmentRequest request, CancellationToken ct = default)
    {
        var exists = await db.Departments.AnyAsync(d => d.Code == request.Code || d.Name == request.Name, ct);
        if (exists) throw new ConflictException("Department with the same name or code already exists.");

        var dept = new Department
        {
            Name = request.Name.Trim(),
            Code = request.Code.Trim().ToUpperInvariant(),
            Description = request.Description?.Trim()
        };
        db.Departments.Add(dept);
        await db.SaveChangesAsync(ct);
        return new DepartmentDto(dept.Id, dept.Name, dept.Code, dept.Description, dept.IsActive);
    }

    public async Task<DepartmentDto> UpdateDepartmentAsync(Guid id, UpdateDepartmentRequest request, CancellationToken ct = default)
    {
        var dept = await db.Departments.FirstOrDefaultAsync(d => d.Id == id, ct)
            ?? throw new NotFoundException("Department not found.");
        dept.Name = request.Name.Trim();
        dept.Code = request.Code.Trim().ToUpperInvariant();
        dept.Description = request.Description?.Trim();
        dept.IsActive = request.IsActive;
        await db.SaveChangesAsync(ct);
        return new DepartmentDto(dept.Id, dept.Name, dept.Code, dept.Description, dept.IsActive);
    }

    public async Task<PagedResult<ShiftDto>> GetShiftsAsync(PaginationQuery paging, CancellationToken ct = default)
    {
        var query = db.Shifts.AsNoTracking().OrderBy(s => s.Name);
        var total = await query.CountAsync(ct);
        var items = await query.Skip(paging.Skip).Take(paging.NormalizedPageSize)
            .Select(s => new ShiftDto(s.Id, s.Name, s.StartTime, s.EndTime, s.GraceMinutes, s.WorkingDays, s.IsActive))
            .ToListAsync(ct);
        return new PagedResult<ShiftDto>(items, paging.NormalizedPage, paging.NormalizedPageSize, total);
    }

    public async Task<ShiftDto> CreateShiftAsync(CreateShiftRequest request, CancellationToken ct = default)
    {
        var shift = new Shift
        {
            Name = request.Name.Trim(),
            StartTime = request.StartTime,
            EndTime = request.EndTime,
            GraceMinutes = request.GraceMinutes,
            WorkingDays = request.WorkingDays
        };
        db.Shifts.Add(shift);
        await db.SaveChangesAsync(ct);
        return new ShiftDto(shift.Id, shift.Name, shift.StartTime, shift.EndTime, shift.GraceMinutes, shift.WorkingDays, shift.IsActive);
    }

    public async Task<ShiftDto> UpdateShiftAsync(Guid id, UpdateShiftRequest request, CancellationToken ct = default)
    {
        var shift = await db.Shifts.FirstOrDefaultAsync(s => s.Id == id, ct)
            ?? throw new NotFoundException("Shift not found.");
        shift.Name = request.Name.Trim();
        shift.StartTime = request.StartTime;
        shift.EndTime = request.EndTime;
        shift.GraceMinutes = request.GraceMinutes;
        shift.WorkingDays = request.WorkingDays;
        shift.IsActive = request.IsActive;
        await db.SaveChangesAsync(ct);
        return new ShiftDto(shift.Id, shift.Name, shift.StartTime, shift.EndTime, shift.GraceMinutes, shift.WorkingDays, shift.IsActive);
    }

    public async Task<PagedResult<OfficeLocationDto>> GetOfficeLocationsAsync(PaginationQuery paging, CancellationToken ct = default)
    {
        var query = db.OfficeLocations.AsNoTracking().OrderBy(o => o.Name);
        var total = await query.CountAsync(ct);
        var items = await query.Skip(paging.Skip).Take(paging.NormalizedPageSize)
            .Select(o => new OfficeLocationDto(o.Id, o.Name, o.Latitude, o.Longitude, o.RadiusMeters, o.IsActive))
            .ToListAsync(ct);
        return new PagedResult<OfficeLocationDto>(items, paging.NormalizedPage, paging.NormalizedPageSize, total);
    }

    public async Task<OfficeLocationDto> CreateOfficeLocationAsync(CreateOfficeLocationRequest request, CancellationToken ct = default)
    {
        var loc = new OfficeLocation
        {
            Name = request.Name.Trim(),
            Latitude = request.Latitude,
            Longitude = request.Longitude,
            RadiusMeters = request.RadiusMeters
        };
        db.OfficeLocations.Add(loc);
        await db.SaveChangesAsync(ct);
        return new OfficeLocationDto(loc.Id, loc.Name, loc.Latitude, loc.Longitude, loc.RadiusMeters, loc.IsActive);
    }

    public async Task<OfficeLocationDto> UpdateOfficeLocationAsync(Guid id, UpdateOfficeLocationRequest request, CancellationToken ct = default)
    {
        var loc = await db.OfficeLocations.FirstOrDefaultAsync(o => o.Id == id, ct)
            ?? throw new NotFoundException("Office location not found.");
        loc.Name = request.Name.Trim();
        loc.Latitude = request.Latitude;
        loc.Longitude = request.Longitude;
        loc.RadiusMeters = request.RadiusMeters;
        loc.IsActive = request.IsActive;
        await db.SaveChangesAsync(ct);
        return new OfficeLocationDto(loc.Id, loc.Name, loc.Latitude, loc.Longitude, loc.RadiusMeters, loc.IsActive);
    }

    public async Task<PagedResult<HolidayDto>> GetHolidaysAsync(int? year, PaginationQuery paging, CancellationToken ct = default)
    {
        var query = db.Holidays.AsNoTracking().AsQueryable();
        if (year.HasValue)
        {
            var start = new DateOnly(year.Value, 1, 1);
            var end = new DateOnly(year.Value, 12, 31);
            query = query.Where(h => h.Date >= start && h.Date <= end);
        }
        query = query.OrderBy(h => h.Date);
        var total = await query.CountAsync(ct);
        var items = await query.Skip(paging.Skip).Take(paging.NormalizedPageSize)
            .Select(h => new HolidayDto(h.Id, h.Name, h.Date, h.Description))
            .ToListAsync(ct);
        return new PagedResult<HolidayDto>(items, paging.NormalizedPage, paging.NormalizedPageSize, total);
    }

    public async Task<HolidayDto> CreateHolidayAsync(CreateHolidayRequest request, CancellationToken ct = default)
    {
        if (await db.Holidays.AnyAsync(h => h.Date == request.Date, ct))
            throw new ConflictException($"A holiday already exists on {request.Date}.");

        var holiday = new Holiday
        {
            Name = request.Name.Trim(),
            Date = request.Date,
            Description = request.Description?.Trim()
        };
        db.Holidays.Add(holiday);
        await db.SaveChangesAsync(ct);
        return new HolidayDto(holiday.Id, holiday.Name, holiday.Date, holiday.Description);
    }

    public async Task DeleteHolidayAsync(Guid id, CancellationToken ct = default)
    {
        var holiday = await db.Holidays.FirstOrDefaultAsync(h => h.Id == id, ct)
            ?? throw new NotFoundException("Holiday not found.");
        db.Holidays.Remove(holiday);
        await db.SaveChangesAsync(ct);
    }
}
