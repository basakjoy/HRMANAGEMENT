using HrManagement.Domain.Enums;

namespace HrManagement.Domain.Entities;

public class LeaveType : BaseEntity
{
    public string Name { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public int AnnualEntitlementDays { get; set; }
    public bool IsPaid { get; set; } = true;
    public int CarryForwardLimit { get; set; }
    public bool IsActive { get; set; } = true;
}

public class LeaveBalance : BaseEntity
{
    public Guid EmployeeId { get; set; }
    public Employee Employee { get; set; } = null!;
    public Guid LeaveTypeId { get; set; }
    public LeaveType LeaveType { get; set; } = null!;
    public int Year { get; set; }

    public decimal EntitledDays { get; set; }
    public decimal CarriedForwardDays { get; set; }
    public decimal UsedDays { get; set; }

    public decimal RemainingDays => EntitledDays + CarriedForwardDays - UsedDays;
}

public class LeaveRequest : BaseEntity
{
    public Guid EmployeeId { get; set; }
    public Employee Employee { get; set; } = null!;
    public Guid LeaveTypeId { get; set; }
    public LeaveType LeaveType { get; set; } = null!;

    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public bool IsHalfDay { get; set; }
    public decimal TotalDays { get; set; }
    public string Reason { get; set; } = string.Empty;
    public LeaveStatus Status { get; set; } = LeaveStatus.Pending;

    public Guid? ReviewedByEmployeeId { get; set; }
    public Employee? ReviewedByEmployee { get; set; }
    public DateTime? ReviewedAtUtc { get; set; }
    public string? ReviewNotes { get; set; }
}
