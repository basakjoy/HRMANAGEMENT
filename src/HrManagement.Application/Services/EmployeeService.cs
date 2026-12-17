using HrManagement.Application.Abstractions;
using HrManagement.Application.Common;
using HrManagement.Application.DTOs;
using HrManagement.Domain.Abstractions;
using HrManagement.Domain.Calculators;
using HrManagement.Domain.Entities;
using HrManagement.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace HrManagement.Application.Services;

public sealed class EmployeeService(
    IAppDbContext db,
    ICurrentUserService currentUser,
    IPasswordHasher passwordHasher,
    IClock clock)
{
    public async Task<PagedResult<EmployeeDto>> GetAllAsync(
        PaginationQuery paging,
        Guid? departmentId = null,
        bool? isActive = null,
        string? search = null,
        CancellationToken ct = default)
    {
        var role = currentUser.Role ?? throw new UnauthorizedException("Not authenticated.");
        if (role == Role.Employee)
            throw new ForbiddenException("Employees cannot list all employees.");

        var query = db.Employees
            .AsNoTracking()
            .Include(e => e.Department)
            .Include(e => e.Manager)
            .Include(e => e.Shift)
            .Include(e => e.OfficeLocation)
            .Include(e => e.UserAccount)
            .AsQueryable();

        if (role == Role.Manager)
        {
            var myEmpId = currentUser.EmployeeId;
            query = query.Where(e => e.Id == myEmpId || e.ManagerId == myEmpId);
        }

        if (departmentId.HasValue)
            query = query.Where(e => e.DepartmentId == departmentId.Value);

        if (isActive.HasValue)
            query = query.Where(e => e.IsActive == isActive.Value);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            query = query.Where(e =>
                e.FirstName.ToLower().Contains(term) ||
                e.LastName.ToLower().Contains(term) ||
                e.EmployeeCode.ToLower().Contains(term) ||
                e.Email.ToLower().Contains(term));
        }

        query = query.OrderBy(e => e.EmployeeCode);

        var total = await query.CountAsync(ct);
        var entities = await query.Skip(paging.Skip).Take(paging.NormalizedPageSize).ToListAsync(ct);
        var items = entities.Select(MapDto).ToList();

        return new PagedResult<EmployeeDto>(items, paging.NormalizedPage, paging.NormalizedPageSize, total);
    }

    public async Task<EmployeeDto> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        var employee = await db.Employees
            .AsNoTracking()
            .Include(e => e.Department)
            .Include(e => e.Manager)
            .Include(e => e.Shift)
            .Include(e => e.OfficeLocation)
            .Include(e => e.UserAccount)
            .FirstOrDefaultAsync(e => e.Id == id, ct)
            ?? throw new NotFoundException("Employee not found.");

        EnsureCanViewEmployee(employee);
        return MapDto(employee);
    }

    public async Task<EmployeeDto> CreateWithAccountAsync(CreateEmployeeWithAccountRequest request, CancellationToken ct = default)
    {
        var callerRole = currentUser.Role ?? throw new UnauthorizedException("Not authenticated.");
        if (callerRole != Role.Admin && request.Role is Role.Admin or Role.HR)
            throw new ForbiddenException("Only Admin can create Admin or HR accounts.");

        var emailNorm = request.Email.Trim().ToLowerInvariant();
        var codeNorm = request.EmployeeCode.Trim().ToUpperInvariant();

        if (await db.Employees.AnyAsync(e => e.EmployeeCode == codeNorm || e.Email.ToLower() == emailNorm, ct) ||
            await db.UserAccounts.AnyAsync(u => u.Email.ToLower() == emailNorm, ct))
        {
            throw new ConflictException("An employee or user account with the same code or email already exists.");
        }

        if (!await db.Departments.AnyAsync(d => d.Id == request.DepartmentId, ct))
            throw new BadRequestException("Invalid DepartmentId.");

        if (!await db.Shifts.AnyAsync(s => s.Id == request.ShiftId, ct))
            throw new BadRequestException("Invalid ShiftId.");

        if (request.OfficeLocationId.HasValue &&
            !await db.OfficeLocations.AnyAsync(o => o.Id == request.OfficeLocationId.Value, ct))
            throw new BadRequestException("Invalid OfficeLocationId.");

        if (request.ManagerId.HasValue &&
            !await db.Employees.AnyAsync(e => e.Id == request.ManagerId.Value && e.IsActive, ct))
            throw new BadRequestException("Invalid or inactive ManagerId.");

        var employee = new Employee
        {
            EmployeeCode = codeNorm,
            FirstName = request.FirstName.Trim(),
            LastName = request.LastName.Trim(),
            Email = emailNorm,
            Phone = request.Phone?.Trim(),
            Designation = request.Designation.Trim(),
            DepartmentId = request.DepartmentId,
            ManagerId = request.ManagerId,
            ShiftId = request.ShiftId,
            OfficeLocationId = request.OfficeLocationId,
            JoinDate = request.JoinDate,
            BaseSalary = request.BaseSalary,
            Allowances = request.Allowances,
            IsActive = true
        };

        var user = new UserAccount
        {
            Email = emailNorm,
            PasswordHash = passwordHasher.Hash(request.Password),
            Role = request.Role,
            IsActive = true,
            EmployeeId = employee.Id
        };

        db.Employees.Add(employee);
        db.UserAccounts.Add(user);

        // Initialize leave balances for current year
        var currentYear = clock.CompanyToday.Year;
        var leaveTypes = await db.LeaveTypes.Where(lt => lt.IsActive).ToListAsync(ct);
        foreach (var lt in leaveTypes)
        {
            var entitled = LeaveEntitlementCalculator.CalculateAnnualEntitlement(
                lt.AnnualEntitlementDays, employee.JoinDate, currentYear);

            db.LeaveBalances.Add(new LeaveBalance
            {
                EmployeeId = employee.Id,
                LeaveTypeId = lt.Id,
                Year = currentYear,
                EntitledDays = entitled,
                CarriedForwardDays = 0m,
                UsedDays = 0m
            });
        }

        await db.SaveChangesAsync(ct);
        return await GetByIdAsync(employee.Id, ct);
    }

    public async Task<EmployeeDto> UpdateAsync(Guid id, UpdateEmployeeRequest request, CancellationToken ct = default)
    {
        var callerRole = currentUser.Role ?? throw new UnauthorizedException("Not authenticated.");
        var employee = await db.Employees
            .Include(e => e.UserAccount)
            .FirstOrDefaultAsync(e => e.Id == id, ct)
            ?? throw new NotFoundException("Employee not found.");

        if (request.ManagerId.HasValue)
        {
            await EnsureNoManagerCycleAsync(id, request.ManagerId.Value, ct);
        }

        if (request.Role.HasValue && employee.UserAccount is not null && request.Role.Value != employee.UserAccount.Role)
        {
            if (callerRole != Role.Admin && (request.Role.Value is Role.Admin or Role.HR || employee.UserAccount.Role is Role.Admin or Role.HR))
                throw new ForbiddenException("Only Admin can assign or change Admin/HR roles.");

            employee.UserAccount.Role = request.Role.Value;
        }

        employee.FirstName = request.FirstName.Trim();
        employee.LastName = request.LastName.Trim();
        employee.Phone = request.Phone?.Trim();
        employee.Designation = request.Designation.Trim();
        employee.DepartmentId = request.DepartmentId;
        employee.ManagerId = request.ManagerId;
        employee.ShiftId = request.ShiftId;
        employee.OfficeLocationId = request.OfficeLocationId;
        employee.BaseSalary = request.BaseSalary;
        employee.Allowances = request.Allowances;

        await db.SaveChangesAsync(ct);
        return await GetByIdAsync(employee.Id, ct);
    }

    public async Task DeactivateAsync(Guid id, CancellationToken ct = default)
    {
        var employee = await db.Employees
            .Include(e => e.UserAccount)
            .FirstOrDefaultAsync(e => e.Id == id, ct)
            ?? throw new NotFoundException("Employee not found.");

        employee.IsActive = false;
        if (employee.UserAccount is not null)
        {
            employee.UserAccount.IsActive = false;
            var activeTokens = await db.RefreshTokens
                .Where(rt => rt.UserAccountId == employee.UserAccount.Id && rt.RevokedAtUtc == null)
                .ToListAsync(ct);
            foreach (var rt in activeTokens)
                rt.RevokedAtUtc = clock.UtcNow;
        }

        await db.SaveChangesAsync(ct);
    }

    private async Task EnsureNoManagerCycleAsync(Guid employeeId, Guid proposedManagerId, CancellationToken ct)
    {
        if (employeeId == proposedManagerId)
            throw new BadRequestException("An employee cannot be their own manager.");

        var visited = new HashSet<Guid> { employeeId };
        Guid? cursor = proposedManagerId;

        while (cursor.HasValue)
        {
            if (!visited.Add(cursor.Value))
                throw new BadRequestException("Manager hierarchy cycle detected.");

            cursor = await db.Employees
                .AsNoTracking()
                .Where(e => e.Id == cursor.Value)
                .Select(e => e.ManagerId)
                .FirstOrDefaultAsync(ct);
        }
    }

    private void EnsureCanViewEmployee(Employee target)
    {
        var role = currentUser.Role ?? throw new UnauthorizedException("Not authenticated.");
        if (role is Role.Admin or Role.HR)
            return;

        if (role == Role.Manager && (target.Id == currentUser.EmployeeId || target.ManagerId == currentUser.EmployeeId))
            return;

        if (role == Role.Employee && target.Id == currentUser.EmployeeId)
            return;

        throw new ForbiddenException("You do not have permission to view this employee.");
    }

    private EmployeeDto MapDto(Employee e)
    {
        var canSeeSalary = currentUser.Role is Role.Admin or Role.HR || e.Id == currentUser.EmployeeId;

        return new EmployeeDto(
            Id: e.Id,
            EmployeeCode: e.EmployeeCode,
            FirstName: e.FirstName,
            LastName: e.LastName,
            FullName: e.FullName,
            Email: e.Email,
            Phone: e.Phone,
            Designation: e.Designation,
            DepartmentId: e.DepartmentId,
            DepartmentName: e.Department?.Name ?? string.Empty,
            ManagerId: e.ManagerId,
            ManagerName: e.Manager?.FullName,
            ShiftId: e.ShiftId,
            ShiftName: e.Shift?.Name ?? string.Empty,
            OfficeLocationId: e.OfficeLocationId,
            OfficeLocationName: e.OfficeLocation?.Name,
            JoinDate: e.JoinDate,
            BaseSalary: canSeeSalary ? e.BaseSalary : null,
            Allowances: canSeeSalary ? e.Allowances : null,
            IsActive: e.IsActive,
            Role: e.UserAccount?.Role);
    }
}
