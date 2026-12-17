using HrManagement.Application.Common;
using HrManagement.Application.DTOs;
using HrManagement.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HrManagement.Api.Controllers;

[ApiController]
[Route("api/payroll")]
[Authorize]
public sealed class PayrollController(PayrollService payrollService) : ControllerBase
{
    [HttpPost("runs")]
    [Authorize(Policy = "HROrAdmin")]
    public async Task<ActionResult<PayrollRunDto>> Generate([FromBody] GeneratePayrollRequest request, CancellationToken ct) =>
        Ok(await payrollService.GenerateAsync(request, ct));

    [HttpPost("runs/{id:guid}/finalize")]
    [Authorize(Policy = "HROrAdmin")]
    public async Task<ActionResult<PayrollRunDto>> Finalize(Guid id, CancellationToken ct) =>
        Ok(await payrollService.FinalizeAsync(id, ct));

    [HttpGet("runs")]
    [Authorize(Policy = "HROrAdmin")]
    public async Task<ActionResult<PagedResult<PayrollRunDto>>> GetRuns(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default) =>
        Ok(await payrollService.GetRunsAsync(new PaginationQuery(page, pageSize), ct));

    [HttpGet("payslips")]
    public async Task<ActionResult<PagedResult<PayslipDto>>> GetPayslips(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] int? year = null,
        [FromQuery] int? month = null,
        [FromQuery] Guid? employeeId = null,
        CancellationToken ct = default) =>
        Ok(await payrollService.GetPayslipsAsync(new PaginationQuery(page, pageSize), year, month, employeeId, ct));

    [HttpGet("payslips/{id:guid}/pdf")]
    public async Task<IActionResult> DownloadPdf(Guid id, CancellationToken ct)
    {
        var (bytes, fileName) = await payrollService.DownloadPayslipPdfAsync(id, ct);
        return File(bytes, "application/pdf", fileName);
    }
}
