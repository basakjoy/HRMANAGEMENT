using HrManagement.Domain.Enums;

namespace HrManagement.Domain.Entities;

public class PayrollRun : BaseEntity
{
    public int Year { get; set; }
    public int Month { get; set; }
    public PayrollRunStatus Status { get; set; } = PayrollRunStatus.Draft;
    public DateTime GeneratedAtUtc { get; set; }
    public DateTime? FinalizedAtUtc { get; set; }
    public Guid? FinalizedByUserId { get; set; }

    public ICollection<Payslip> Payslips { get; set; } = new List<Payslip>();
}

public class Payslip : BaseEntity
{
    public Guid PayrollRunId { get; set; }
    public PayrollRun PayrollRun { get; set; } = null!;
    public Guid EmployeeId { get; set; }
    public Employee Employee { get; set; } = null!;

    public string EmployeeCode { get; set; } = string.Empty;
    public string EmployeeName { get; set; } = string.Empty;
    public string DepartmentName { get; set; } = string.Empty;
    public string Designation { get; set; } = string.Empty;

    public int Year { get; set; }
    public int Month { get; set; }

    public int TotalWorkingDays { get; set; }
    public int WorkedDays { get; set; }
    public int AbsentDays { get; set; }
    public decimal UnpaidLeaveDays { get; set; }
    public int LateArrivals { get; set; }
    public int LatePenaltyDays { get; set; }
    public decimal OvertimeHours { get; set; }

    public decimal BaseSalary { get; set; }
    public decimal Allowances { get; set; }
    public decimal ProRatedBase { get; set; }
    public decimal ProRatedAllowances { get; set; }
    public decimal OvertimePay { get; set; }
    public decimal GrossPay { get; set; }

    public decimal AbsentDeduction { get; set; }
    public decimal UnpaidLeaveDeduction { get; set; }
    public decimal LateDeduction { get; set; }
    public decimal TotalDeductions { get; set; }
    public decimal NetPay { get; set; }
}
