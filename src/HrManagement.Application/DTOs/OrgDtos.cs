using HrManagement.Domain.Enums;

namespace HrManagement.Application.DTOs;

public sealed record DepartmentDto(Guid Id, string Name, string Code, string? Description, bool IsActive);
public sealed record CreateDepartmentRequest(string Name, string Code, string? Description);
public sealed record UpdateDepartmentRequest(string Name, string Code, string? Description, bool IsActive);

public sealed record ShiftDto(
    Guid Id,
    string Name,
    TimeOnly StartTime,
    TimeOnly EndTime,
    int GraceMinutes,
    WorkingDayMask WorkingDays,
    bool IsActive);

public sealed record CreateShiftRequest(
    string Name,
    TimeOnly StartTime,
    TimeOnly EndTime,
    int GraceMinutes,
    WorkingDayMask WorkingDays);

public sealed record UpdateShiftRequest(
    string Name,
    TimeOnly StartTime,
    TimeOnly EndTime,
    int GraceMinutes,
    WorkingDayMask WorkingDays,
    bool IsActive);

public sealed record OfficeLocationDto(
    Guid Id,
    string Name,
    double Latitude,
    double Longitude,
    double RadiusMeters,
    bool IsActive);

public sealed record CreateOfficeLocationRequest(
    string Name,
    double Latitude,
    double Longitude,
    double RadiusMeters);

public sealed record UpdateOfficeLocationRequest(
    string Name,
    double Latitude,
    double Longitude,
    double RadiusMeters,
    bool IsActive);

public sealed record HolidayDto(Guid Id, string Name, DateOnly Date, string? Description);
public sealed record CreateHolidayRequest(string Name, DateOnly Date, string? Description);
