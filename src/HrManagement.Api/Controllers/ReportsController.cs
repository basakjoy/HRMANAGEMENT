using HrManagement.Application.DTOs;
using HrManagement.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HrManagement.Api.Controllers;

[ApiController]
[Route("api/reports")]
[Authorize]
public sealed class ReportsController(ReportService reportService) : ControllerBase
{
    [HttpGet("dashboard")]
    public async Task<ActionResult<DashboardReportDto>> GetDashboard(CancellationToken ct) =>
        Ok(await reportService.GetDashboardAsync(ct));

    [HttpGet("attendance/monthly")]
    public async Task<ActionResult<IReadOnlyList<MonthlyAttendanceSummaryDto>>> GetMonthlyAttendance(
        [FromQuery] int year,
        [FromQuery] int month,
        CancellationToken ct) =>
        Ok(await reportService.GetMonthlyAttendanceSummaryAsync(year, month, ct));

    [HttpGet("attendance/monthly/export")]
    public async Task<IActionResult> ExportMonthlyAttendance(
        [FromQuery] int year,
        [FromQuery] int month,
        CancellationToken ct)
    {
        var (bytes, fileName) = await reportService.ExportMonthlyAttendanceExcelAsync(year, month, ct);
        return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
    }
}
