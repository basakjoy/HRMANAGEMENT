namespace HrManagement.Application.Common;

public sealed class CompanySettings
{
    public string TimeZone { get; set; } = "Asia/Dhaka";
    public bool GeofenceEnabled { get; set; }
    public decimal OvertimeMultiplier { get; set; } = 1.5m;
    public decimal ShiftHoursPerDay { get; set; } = 8m;
}
