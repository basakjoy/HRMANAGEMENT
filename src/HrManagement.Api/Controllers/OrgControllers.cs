using HrManagement.Application.Common;
using HrManagement.Application.DTOs;
using HrManagement.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HrManagement.Api.Controllers;

[ApiController]
[Route("api/departments")]
[Authorize]
public sealed class DepartmentsController(OrgService orgService) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<DepartmentDto>>> GetAll(
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default) =>
        Ok(await orgService.GetDepartmentsAsync(new PaginationQuery(page, pageSize), ct));

    [HttpPost]
    [Authorize(Policy = "HROrAdmin")]
    public async Task<ActionResult<DepartmentDto>> Create([FromBody] CreateDepartmentRequest request, CancellationToken ct)
    {
        var created = await orgService.CreateDepartmentAsync(request, ct);
        return CreatedAtAction(nameof(GetAll), new { id = created.Id }, created);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Policy = "HROrAdmin")]
    public async Task<ActionResult<DepartmentDto>> Update(Guid id, [FromBody] UpdateDepartmentRequest request, CancellationToken ct) =>
        Ok(await orgService.UpdateDepartmentAsync(id, request, ct));
}

[ApiController]
[Route("api/shifts")]
[Authorize]
public sealed class ShiftsController(OrgService orgService) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<ShiftDto>>> GetAll(
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default) =>
        Ok(await orgService.GetShiftsAsync(new PaginationQuery(page, pageSize), ct));

    [HttpPost]
    [Authorize(Policy = "HROrAdmin")]
    public async Task<ActionResult<ShiftDto>> Create([FromBody] CreateShiftRequest request, CancellationToken ct)
    {
        var created = await orgService.CreateShiftAsync(request, ct);
        return CreatedAtAction(nameof(GetAll), new { id = created.Id }, created);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Policy = "HROrAdmin")]
    public async Task<ActionResult<ShiftDto>> Update(Guid id, [FromBody] UpdateShiftRequest request, CancellationToken ct) =>
        Ok(await orgService.UpdateShiftAsync(id, request, ct));
}

[ApiController]
[Route("api/office-locations")]
[Authorize]
public sealed class OfficeLocationsController(OrgService orgService) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<OfficeLocationDto>>> GetAll(
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default) =>
        Ok(await orgService.GetOfficeLocationsAsync(new PaginationQuery(page, pageSize), ct));

    [HttpPost]
    [Authorize(Policy = "HROrAdmin")]
    public async Task<ActionResult<OfficeLocationDto>> Create([FromBody] CreateOfficeLocationRequest request, CancellationToken ct)
    {
        var created = await orgService.CreateOfficeLocationAsync(request, ct);
        return CreatedAtAction(nameof(GetAll), new { id = created.Id }, created);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Policy = "HROrAdmin")]
    public async Task<ActionResult<OfficeLocationDto>> Update(Guid id, [FromBody] UpdateOfficeLocationRequest request, CancellationToken ct) =>
        Ok(await orgService.UpdateOfficeLocationAsync(id, request, ct));
}

[ApiController]
[Route("api/holidays")]
[Authorize]
public sealed class HolidaysController(OrgService orgService) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<HolidayDto>>> GetAll(
        [FromQuery] int? year = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default) =>
        Ok(await orgService.GetHolidaysAsync(year, new PaginationQuery(page, pageSize), ct));

    [HttpPost]
    [Authorize(Policy = "HROrAdmin")]
    public async Task<ActionResult<HolidayDto>> Create([FromBody] CreateHolidayRequest request, CancellationToken ct)
    {
        var created = await orgService.CreateHolidayAsync(request, ct);
        return CreatedAtAction(nameof(GetAll), new { id = created.Id }, created);
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Policy = "HROrAdmin")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await orgService.DeleteHolidayAsync(id, ct);
        return NoContent();
    }
}
