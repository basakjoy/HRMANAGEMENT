using HrManagement.Application.Common;
using HrManagement.Application.DTOs;
using HrManagement.Application.Services;
using HrManagement.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HrManagement.Api.Controllers;

[ApiController]
[Route("api/attendance")]
[Authorize]
public sealed class AttendanceController(AttendanceService attendanceService) : ControllerBase
{
    [HttpPost("check-in")]
    public async Task<ActionResult<AttendanceRecordDto>> CheckIn([FromBody] CheckInRequest request, CancellationToken ct) =>
        Ok(await attendanceService.CheckInAsync(request, ct));

    [HttpPost("check-out")]
    public async Task<ActionResult<AttendanceRecordDto>> CheckOut([FromBody] CheckOutRequest request, CancellationToken ct) =>
        Ok(await attendanceService.CheckOutAsync(request, ct));

    [HttpGet]
    public async Task<ActionResult<PagedResult<AttendanceRecordDto>>> GetRecords(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] Guid? employeeId = null,
        [FromQuery] DateOnly? fromDate = null,
        [FromQuery] DateOnly? toDate = null,
        CancellationToken ct = default) =>
        Ok(await attendanceService.GetRecordsAsync(new PaginationQuery(page, pageSize), employeeId, fromDate, toDate, ct));

    [HttpPost("manual")]
    [Authorize(Policy = "HROrAdmin")]
    public async Task<ActionResult<AttendanceRecordDto>> CreateManual([FromBody] ManualAttendanceRequest request, CancellationToken ct)
    {
        var created = await attendanceService.CreateManualAsync(request, ct);
        return CreatedAtAction(nameof(GetRecords), new { employeeId = created.EmployeeId }, created);
    }

    [HttpPost("corrections")]
    public async Task<ActionResult<AttendanceCorrectionDto>> RequestCorrection([FromBody] RequestCorrectionDto request, CancellationToken ct)
    {
        var created = await attendanceService.RequestCorrectionAsync(request, ct);
        return CreatedAtAction(nameof(GetCorrections), new { id = created.Id }, created);
    }

    [HttpGet("corrections")]
    public async Task<ActionResult<PagedResult<AttendanceCorrectionDto>>> GetCorrections(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] CorrectionStatus? status = null,
        CancellationToken ct = default) =>
        Ok(await attendanceService.GetCorrectionsAsync(new PaginationQuery(page, pageSize), status, ct));

    [HttpPost("corrections/{id:guid}/review")]
    [Authorize(Policy = "ManagerOrAbove")]
    public async Task<ActionResult<AttendanceCorrectionDto>> ReviewCorrection(Guid id, [FromBody] ReviewCorrectionDto request, CancellationToken ct) =>
        Ok(await attendanceService.ReviewCorrectionAsync(id, request, ct));
}
