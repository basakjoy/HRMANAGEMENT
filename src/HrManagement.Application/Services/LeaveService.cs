using HrManagement.Application.Abstractions;
using HrManagement.Application.Common;
using HrManagement.Application.DTOs;
using HrManagement.Domain.Abstractions;
using HrManagement.Domain.Calculators;
using HrManagement.Domain.Entities;
using HrManagement.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace HrManagement.Application.Services;

public sealed class LeaveService(
    IAppDbContext db,
    ICurrentUserService currentUser,
    IClock clock,
    INotificationDispatcher notifications)
{
    public async Task<IReadOnlyList<LeaveTypeDto>> GetLeaveTypesAsync(CancellationToken ct = default) =>
        await db.LeaveTypes
            .AsNoTracking()
            .Where(lt => lt.IsActive)
            .OrderBy(lt => lt.Name)
            .Select(lt => new LeaveTypeDto(lt.Id, lt.Name, lt.Code, lt.AnnualEntitlementDays, lt.IsPaid, lt.CarryForwardLimit, lt.IsActive))
            .ToListAsync(ct);

    public async Task<LeaveTypeDto> CreateLeaveTypeAsync(CreateLeaveTypeRequest request, CancellationToken ct = default)
    {
        var code = request.Code.Trim().ToUpperInvariant();
        if (await db.LeaveTypes.AnyAsync(lt => lt.Code == code || lt.Name == request.Name.Trim(), ct))
            throw new ConflictException("Leave type with the same code or name already exists.");

        var lt = new LeaveType
        {
            Name = request.Name.Trim(),
            Code = code,
            AnnualEntitlementDays = request.AnnualEntitlementDays,
            IsPaid = request.IsPaid,
            CarryForwardLimit = request.CarryForwardLimit
        };
        db.LeaveTypes.Add(lt);
        await db.SaveChangesAsync(ct);
        return new LeaveTypeDto(lt.Id, lt.Name, lt.Code, lt.AnnualEntitlementDays, lt.IsPaid, lt.CarryForwardLimit, lt.IsActive);
    }

    public async Task<IReadOnlyList<LeaveBalanceDto>> GetMyBalancesAsync(int? year = null, CancellationToken ct = default)
    {
        var employeeId = currentUser.EmployeeId
            ?? throw new ForbiddenException("Only employees have leave balances.");

        var targetYear = year ?? clock.CompanyToday.Year;
        await EnsureEmployeeBalancesForYearAsync(employeeId, targetYear, ct);

        var balances = await db.LeaveBalances
            .AsNoTracking()
            .Include(b => b.LeaveType)
            .Where(b => b.EmployeeId == employeeId && b.Year == targetYear)
            .OrderBy(b => b.LeaveType.Name)
            .ToListAsync(ct);

        return balances.Select(b => new LeaveBalanceDto(
            b.Id,
            b.EmployeeId,
            b.LeaveTypeId,
            b.LeaveType.Name,
            b.LeaveType.Code,
            b.LeaveType.IsPaid,
            b.Year,
            b.EntitledDays,
            b.CarriedForwardDays,
            b.UsedDays,
            b.RemainingDays)).ToList();
    }

    public async Task<LeaveRequestDto> CreateRequestAsync(CreateLeaveRequestDto request, CancellationToken ct = default)
    {
        var employeeId = currentUser.EmployeeId
            ?? throw new ForbiddenException("Only employees can submit leave requests.");

        if (request.StartDate.Year != request.EndDate.Year)
            throw new BadRequestException("Leave requests cannot span two calendar years.");

        var employee = await db.Employees
            .Include(e => e.Shift)
            .FirstOrDefaultAsync(e => e.Id == employeeId && e.IsActive, ct)
            ?? throw new NotFoundException("Active employee profile not found.");

        var leaveType = await db.LeaveTypes
            .FirstOrDefaultAsync(lt => lt.Id == request.LeaveTypeId && lt.IsActive, ct)
            ?? throw new NotFoundException("Active leave type not found.");

        var holidays = (await db.Holidays.AsNoTracking()
            .Where(h => h.Date >= request.StartDate && h.Date <= request.EndDate)
            .Select(h => h.Date)
            .ToListAsync(ct)).ToHashSet();

        var workingDays = WorkingDayHelper.CountWorkingDays(
            request.StartDate, request.EndDate, employee.Shift.WorkingDays, holidays);

        if (workingDays == 0)
            throw new BadRequestException("Selected date range contains no working days.");

        var totalDays = request.IsHalfDay ? 0.5m : workingDays;

        // Reject overlapping Pending or Approved requests
        var hasOverlap = await db.LeaveRequests.AnyAsync(
            lr => lr.EmployeeId == employeeId &&
                  (lr.Status == LeaveStatus.Pending || lr.Status == LeaveStatus.Approved) &&
                  lr.StartDate <= request.EndDate &&
                  lr.EndDate >= request.StartDate,
            ct);

        if (hasOverlap)
            throw new ConflictException("Leave request overlaps with an existing pending or approved leave request.");

        // Check balance considering pending requests
        var year = request.StartDate.Year;
        await EnsureEmployeeBalancesForYearAsync(employeeId, year, ct);

        if (leaveType.IsPaid || leaveType.AnnualEntitlementDays > 0)
        {
            var balance = await db.LeaveBalances
                .FirstOrDefaultAsync(b => b.EmployeeId == employeeId && b.LeaveTypeId == leaveType.Id && b.Year == year, ct)
                ?? throw new BadRequestException("Leave balance not initialized for this year.");

            var pendingDays = (await db.LeaveRequests
                .Where(lr => lr.EmployeeId == employeeId &&
                             lr.LeaveTypeId == leaveType.Id &&
                             lr.Status == LeaveStatus.Pending &&
                             lr.StartDate.Year == year)
                .Select(lr => lr.TotalDays)
                .ToListAsync(ct)).Sum();

            if (balance.RemainingDays - pendingDays < totalDays)
                throw new BadRequestException(
                    $"Insufficient leave balance. Available (after pending): {balance.RemainingDays - pendingDays}, requested: {totalDays}.");
        }

        var leaveRequest = new LeaveRequest
        {
            EmployeeId = employeeId,
            LeaveTypeId = leaveType.Id,
            StartDate = request.StartDate,
            EndDate = request.EndDate,
            IsHalfDay = request.IsHalfDay,
            TotalDays = totalDays,
            Reason = request.Reason.Trim(),
            Status = LeaveStatus.Pending
        };

        db.LeaveRequests.Add(leaveRequest);
        await db.SaveChangesAsync(ct);

        if (employee.ManagerId.HasValue)
        {
            var managerUserId = await db.UserAccounts
                .Where(u => u.EmployeeId == employee.ManagerId.Value && u.IsActive)
                .Select(u => (Guid?)u.Id)
                .FirstOrDefaultAsync(ct);

            if (managerUserId.HasValue)
            {
                await notifications.SendAsync(
                    managerUserId.Value,
                    "New Leave Request",
                    $"{employee.FullName} requested {totalDays} day(s) of {leaveType.Name} ({request.StartDate} to {request.EndDate}).",
                    "LeaveRequested",
                    leaveRequest.Id.ToString(),
                    ct);
            }
        }

        leaveRequest.Employee = employee;
        leaveRequest.LeaveType = leaveType;
        return MapDto(leaveRequest);
    }

    public async Task<PagedResult<LeaveRequestDto>> GetRequestsAsync(
        PaginationQuery paging,
        LeaveStatus? status = null,
        CancellationToken ct = default)
    {
        var role = currentUser.Role ?? throw new UnauthorizedException("Not authenticated.");
        var myEmpId = currentUser.EmployeeId;

        var query = db.LeaveRequests
            .AsNoTracking()
            .Include(lr => lr.Employee)
            .Include(lr => lr.LeaveType)
            .Include(lr => lr.ReviewedByEmployee)
            .AsQueryable();

        if (role == Role.Employee)
            query = query.Where(lr => lr.EmployeeId == myEmpId);
        else if (role == Role.Manager)
            query = query.Where(lr => lr.EmployeeId == myEmpId || lr.Employee.ManagerId == myEmpId);

        if (status.HasValue)
            query = query.Where(lr => lr.Status == status.Value);

        query = query.OrderByDescending(lr => lr.CreatedAtUtc);

        var total = await query.CountAsync(ct);
        var entities = await query.Skip(paging.Skip).Take(paging.NormalizedPageSize).ToListAsync(ct);
        return new PagedResult<LeaveRequestDto>(entities.Select(MapDto).ToList(), paging.NormalizedPage, paging.NormalizedPageSize, total);
    }

    public async Task<LeaveRequestDto> ReviewRequestAsync(
        Guid requestId,
        ReviewLeaveRequestDto review,
        CancellationToken ct = default)
    {
        var role = currentUser.Role ?? throw new UnauthorizedException("Not authenticated.");
        var reviewerEmpId = currentUser.EmployeeId;

        if (role == Role.Employee)
            throw new ForbiddenException("Employees cannot review leave requests.");

        var lr = await db.LeaveRequests
            .Include(x => x.Employee)
            .Include(x => x.LeaveType)
            .FirstOrDefaultAsync(x => x.Id == requestId, ct)
            ?? throw new NotFoundException("Leave request not found.");

        if (lr.EmployeeId == reviewerEmpId)
            throw new ForbiddenException("You cannot approve or reject your own leave request.");

        if (role == Role.Manager)
        {
            if (lr.Employee.ManagerId != reviewerEmpId)
                throw new ForbiddenException("Managers can only review leave requests for their direct reports.");

            if (review.Approve && lr.TotalDays > 5m)
                throw new ForbiddenException("Managers can only approve leave requests up to 5 days; longer requests require HR or Admin approval.");
        }

        if (lr.Status != LeaveStatus.Pending)
            throw new BadRequestException("Leave request has already been reviewed.");

        lr.Status = review.Approve ? LeaveStatus.Approved : LeaveStatus.Rejected;
        lr.ReviewedByEmployeeId = reviewerEmpId;
        lr.ReviewedAtUtc = clock.UtcNow;
        lr.ReviewNotes = review.ReviewNotes?.Trim();

        if (review.Approve)
        {
            var balance = await db.LeaveBalances
                .FirstOrDefaultAsync(b => b.EmployeeId == lr.EmployeeId && b.LeaveTypeId == lr.LeaveTypeId && b.Year == lr.StartDate.Year, ct);

            if (balance is not null)
            {
                if ((lr.LeaveType.IsPaid || lr.LeaveType.AnnualEntitlementDays > 0) && balance.RemainingDays < lr.TotalDays)
                    throw new BadRequestException("Insufficient leave balance to approve this request.");

                balance.UsedDays += lr.TotalDays;
            }
        }

        await db.SaveChangesAsync(ct);

        var empUserId = await db.UserAccounts
            .Where(u => u.EmployeeId == lr.EmployeeId)
            .Select(u => (Guid?)u.Id)
            .FirstOrDefaultAsync(ct);

        if (empUserId.HasValue)
        {
            await notifications.SendAsync(
                empUserId.Value,
                $"Leave Request {lr.Status}",
                $"Your {lr.LeaveType.Name} request ({lr.StartDate} to {lr.EndDate}) was {lr.Status.ToString().ToLowerInvariant()}.",
                "LeaveReviewed",
                lr.Id.ToString(),
                ct);
        }

        return MapDto(lr);
    }

    public async Task<LeaveRequestDto> CancelRequestAsync(Guid requestId, CancellationToken ct = default)
    {
        var myEmpId = currentUser.EmployeeId
            ?? throw new ForbiddenException("Only employees can cancel leave requests.");

        var lr = await db.LeaveRequests
            .Include(x => x.Employee)
            .Include(x => x.LeaveType)
            .FirstOrDefaultAsync(x => x.Id == requestId, ct)
            ?? throw new NotFoundException("Leave request not found.");

        if (lr.EmployeeId != myEmpId && currentUser.Role is not (Role.Admin or Role.HR))
            throw new ForbiddenException("You can only cancel your own leave requests.");

        if (lr.Status is LeaveStatus.Cancelled or LeaveStatus.Rejected)
            throw new BadRequestException("This leave request cannot be cancelled.");

        if (lr.Status == LeaveStatus.Approved)
        {
            if (lr.StartDate <= clock.CompanyToday)
                throw new BadRequestException("Only future approved leave requests can be cancelled.");

            var balance = await db.LeaveBalances
                .FirstOrDefaultAsync(b => b.EmployeeId == lr.EmployeeId && b.LeaveTypeId == lr.LeaveTypeId && b.Year == lr.StartDate.Year, ct);

            if (balance is not null)
            {
                balance.UsedDays = Math.Max(0m, balance.UsedDays - lr.TotalDays);
            }
        }

        lr.Status = LeaveStatus.Cancelled;
        await db.SaveChangesAsync(ct);
        return MapDto(lr);
    }

    public async Task<IReadOnlyList<TeamLeaveCalendarItemDto>> GetTeamCalendarAsync(
        DateOnly fromDate,
        DateOnly toDate,
        CancellationToken ct = default)
    {
        var role = currentUser.Role ?? throw new UnauthorizedException("Not authenticated.");
        var myEmpId = currentUser.EmployeeId;

        var query = db.LeaveRequests
            .AsNoTracking()
            .Include(lr => lr.Employee)
            .Include(lr => lr.LeaveType)
            .Where(lr => lr.Status == LeaveStatus.Approved &&
                         lr.StartDate <= toDate &&
                         lr.EndDate >= fromDate);

        if (role == Role.Employee)
            query = query.Where(lr => lr.EmployeeId == myEmpId);
        else if (role == Role.Manager)
            query = query.Where(lr => lr.EmployeeId == myEmpId || lr.Employee.ManagerId == myEmpId);

        return await query
            .OrderBy(lr => lr.StartDate)
            .Select(lr => new TeamLeaveCalendarItemDto(
                lr.Id,
                lr.EmployeeId,
                lr.Employee.FirstName + " " + lr.Employee.LastName,
                lr.LeaveType.Name,
                lr.StartDate,
                lr.EndDate,
                lr.IsHalfDay,
                lr.TotalDays))
            .ToListAsync(ct);
    }

    public async Task EnsureEmployeeBalancesForYearAsync(Guid employeeId, int year, CancellationToken ct = default)
    {
        var employee = await db.Employees.AsNoTracking().FirstOrDefaultAsync(e => e.Id == employeeId, ct);
        if (employee is null) return;

        var leaveTypes = await db.LeaveTypes.AsNoTracking().Where(lt => lt.IsActive).ToListAsync(ct);
        var existingTypeIds = (await db.LeaveBalances
            .AsNoTracking()
            .Where(b => b.EmployeeId == employeeId && b.Year == year)
            .Select(b => b.LeaveTypeId)
            .ToListAsync(ct)).ToHashSet();

        var previousBalances = await db.LeaveBalances
            .AsNoTracking()
            .Where(b => b.EmployeeId == employeeId && b.Year == year - 1)
            .ToDictionaryAsync(b => b.LeaveTypeId, ct);

        var added = false;
        foreach (var lt in leaveTypes)
        {
            if (existingTypeIds.Contains(lt.Id))
                continue;

            var entitled = LeaveEntitlementCalculator.CalculateAnnualEntitlement(
                lt.AnnualEntitlementDays, employee.JoinDate, year);

            var carryForward = 0m;
            if (previousBalances.TryGetValue(lt.Id, out var prev))
            {
                carryForward = LeaveEntitlementCalculator.CalculateCarryForward(prev.RemainingDays, lt.CarryForwardLimit);
            }

            db.LeaveBalances.Add(new LeaveBalance
            {
                EmployeeId = employeeId,
                LeaveTypeId = lt.Id,
                Year = year,
                EntitledDays = entitled,
                CarriedForwardDays = carryForward,
                UsedDays = 0m
            });
            added = true;
        }

        if (added)
            await db.SaveChangesAsync(ct);
    }

    private static LeaveRequestDto MapDto(LeaveRequest lr) => new(
        lr.Id,
        lr.EmployeeId,
        lr.Employee?.EmployeeCode ?? string.Empty,
        lr.Employee?.FullName ?? string.Empty,
        lr.LeaveTypeId,
        lr.LeaveType?.Name ?? string.Empty,
        lr.StartDate,
        lr.EndDate,
        lr.IsHalfDay,
        lr.TotalDays,
        lr.Reason,
        lr.Status,
        lr.ReviewedByEmployeeId,
        lr.ReviewedByEmployee?.FullName,
        lr.ReviewedAtUtc,
        lr.ReviewNotes,
        lr.CreatedAtUtc);
}
