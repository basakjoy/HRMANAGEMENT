using HrManagement.Domain.Enums;

namespace HrManagement.Application.DTOs;

public sealed record EmployeeDto(
    Guid Id,
    string EmployeeCode,
    string FirstName,
    string LastName,
    string FullName,
    string Email,
    string? Phone,
    string Designation,
    Guid DepartmentId,
    string DepartmentName,
    Guid? ManagerId,
    string? ManagerName,
    Guid ShiftId,
    string ShiftName,
    Guid? OfficeLocationId,
    string? OfficeLocationName,
    DateOnly JoinDate,
    decimal? BaseSalary,
    decimal? Allowances,
    bool IsActive,
    Role? Role);

public sealed record CreateEmployeeWithAccountRequest(
    string EmployeeCode,
    string FirstName,
    string LastName,
    string Email,
    string? Phone,
    string Designation,
    Guid DepartmentId,
    Guid? ManagerId,
    Guid ShiftId,
    Guid? OfficeLocationId,
    DateOnly JoinDate,
    decimal BaseSalary,
    decimal Allowances,
    string Password,
    Role Role);

public sealed record UpdateEmployeeRequest(
    string FirstName,
    string LastName,
    string? Phone,
    string Designation,
    Guid DepartmentId,
    Guid? ManagerId,
    Guid ShiftId,
    Guid? OfficeLocationId,
    decimal BaseSalary,
    decimal Allowances,
    Role? Role);
