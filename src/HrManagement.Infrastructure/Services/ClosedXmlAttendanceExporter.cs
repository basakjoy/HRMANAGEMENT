using ClosedXML.Excel;
using HrManagement.Application.Abstractions;
using HrManagement.Application.DTOs;

namespace HrManagement.Infrastructure.Services;

public sealed class ClosedXmlAttendanceExporter : IAttendanceExcelExporter
{
    public byte[] ExportMonthlyAttendance(
        int year,
        int month,
        IReadOnlyList<MonthlyAttendanceSummaryDto> summary,
        IReadOnlyList<AttendanceRecordDto> dailyDetails)
    {
        using var workbook = new XLWorkbook();

        var summarySheet = workbook.Worksheets.Add("Summary");
        string[] summaryHeaders =
        [
            "Employee Code", "Employee Name", "Department", "Working Days",
            "Worked Days", "Absent Days", "Paid Leave Days", "Unpaid Leave Days",
            "Late Arrivals", "Overtime Minutes"
        ];
        for (var i = 0; i < summaryHeaders.Length; i++)
        {
            var cell = summarySheet.Cell(1, i + 1);
            cell.Value = summaryHeaders[i];
            cell.Style.Font.Bold = true;
        }

        for (var r = 0; r < summary.Count; r++)
        {
            var row = r + 2;
            var s = summary[r];
            summarySheet.Cell(row, 1).Value = s.EmployeeCode;
            summarySheet.Cell(row, 2).Value = s.EmployeeName;
            summarySheet.Cell(row, 3).Value = s.DepartmentName;
            summarySheet.Cell(row, 4).Value = s.TotalWorkingDays;
            summarySheet.Cell(row, 5).Value = s.WorkedDays;
            summarySheet.Cell(row, 6).Value = s.AbsentDays;
            summarySheet.Cell(row, 7).Value = (double)s.PaidLeaveDays;
            summarySheet.Cell(row, 8).Value = (double)s.UnpaidLeaveDays;
            summarySheet.Cell(row, 9).Value = s.LateArrivals;
            summarySheet.Cell(row, 10).Value = s.TotalOvertimeMinutes;
        }
        summarySheet.Columns().AdjustToContents();

        var detailSheet = workbook.Worksheets.Add("Daily Detail");
        string[] detailHeaders =
        [
            "Date", "Employee Code", "Employee Name", "Status",
            "Check-In (UTC)", "Check-Out (UTC)", "Late Minutes",
            "Early Leave Minutes", "Overtime Minutes", "Worked Minutes", "Missing Checkout"
        ];
        for (var i = 0; i < detailHeaders.Length; i++)
        {
            var cell = detailSheet.Cell(1, i + 1);
            cell.Value = detailHeaders[i];
            cell.Style.Font.Bold = true;
        }

        for (var r = 0; r < dailyDetails.Count; r++)
        {
            var row = r + 2;
            var d = dailyDetails[r];
            detailSheet.Cell(row, 1).Value = d.Date.ToString("yyyy-MM-dd");
            detailSheet.Cell(row, 2).Value = d.EmployeeCode;
            detailSheet.Cell(row, 3).Value = d.EmployeeName;
            detailSheet.Cell(row, 4).Value = d.Status.ToString();
            detailSheet.Cell(row, 5).Value = d.CheckInUtc?.ToString("O") ?? string.Empty;
            detailSheet.Cell(row, 6).Value = d.CheckOutUtc?.ToString("O") ?? string.Empty;
            detailSheet.Cell(row, 7).Value = d.LateMinutes;
            detailSheet.Cell(row, 8).Value = d.EarlyLeaveMinutes;
            detailSheet.Cell(row, 9).Value = d.OvertimeMinutes;
            detailSheet.Cell(row, 10).Value = d.WorkedMinutes;
            detailSheet.Cell(row, 11).Value = d.IsMissingCheckout;
        }
        detailSheet.Columns().AdjustToContents();

        using var ms = new MemoryStream();
        workbook.SaveAs(ms);
        return ms.ToArray();
    }
}
