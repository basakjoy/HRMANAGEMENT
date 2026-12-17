using HrManagement.Application.Common;
using HrManagement.Application.DTOs;
using HrManagement.Application.Services;
using HrManagement.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HrManagement.Api.Controllers;

[ApiController]
[Route("api/leave")]
[Authorize]
public sealed class LeaveController(LeaveService leaveService) : ControllerBase
{
    [HttpGet("types")]
    public async Task<ActionResult<IReadOnlyList<LeaveTypeDto>>> GetTypes(CancellationToken ct) =>
        Ok(await leaveService.GetLeaveTypesAsync(ct));

    [HttpPost("types")]
    [Authorize(Policy = "HROrAdmin")]
    public async Task<ActionResult<LeaveTypeDto>> CreateType([FromBody] CreateLeaveTypeRequest request, CancellationToken ct) =>
        Ok(await leaveService.CreateLeaveTypeAsync(request, ct));

    [HttpGet("balances")]
    public async Task<ActionResult<IReadOnlyList<LeaveBalanceDto>>> GetMyBalances([FromQuery] int? year = null, CancellationToken ct = default) =>
        Ok(await leaveService.GetMyBalancesAsync(year, ct));

    [HttpGet("requests")]
    public async Task<ActionResult<PagedResult<LeaveRequestDto>>> GetRequests(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] LeaveStatus? status = null,
        CancellationToken ct = default) =>
        Ok(await leaveService.GetRequestsAsync(new PaginationQuery(page, pageSize), status, ct));

    [HttpPost("requests")]
    public async Task<ActionResult<LeaveRequestDto>> CreateRequest([FromBody] CreateLeaveRequestDto request, CancellationToken ct)
    {
        var created = await leaveService.CreateRequestAsync(request, ct);
        return CreatedAtAction(nameof(GetRequests), new { id = created.Id }, created);
    }

    [HttpPost("requests/{id:guid}/review")]
    [Authorize(Policy = "ManagerOrAbove")]
    public async Task<ActionResult<LeaveRequestDto>> ReviewRequest(Guid id, [FromBody] ReviewLeaveRequestDto request, CancellationToken ct) =>
        Ok(await leaveService.ReviewRequestAsync(id, request, ct));

    [HttpPost("requests/{id:guid}/cancel")]
    public async Task<ActionResult<LeaveRequestDto>> CancelRequest(Guid id, CancellationToken ct) =>
        Ok(await leaveService.CancelRequestAsync(id, ct));

    [HttpGet("calendar")]
    public async Task<ActionResult<IReadOnlyList<TeamLeaveCalendarItemDto>>> GetTeamCalendar(
        [FromQuery] DateOnly fromDate,
        [FromQuery] DateOnly toDate,
        CancellationToken ct = default) =>
        Ok(await leaveService.GetTeamCalendarAsync(fromDate, toDate, ct));
}
