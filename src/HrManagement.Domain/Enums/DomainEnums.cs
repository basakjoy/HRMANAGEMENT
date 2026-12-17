namespace HrManagement.Domain.Enums;

public enum Role
{
    Admin,
    HR,
    Manager,
    Employee
}

public enum AttendanceStatus
{
    Present,
    Late,
    HalfDay,
    Absent
}

public enum CorrectionStatus
{
    Pending,
    Approved,
    Rejected
}

public enum LeaveStatus
{
    Pending,
    Approved,
    Rejected,
    Cancelled
}

public enum PayrollRunStatus
{
    Draft,
    Finalized
}

[Flags]
public enum WorkingDayMask
{
    None = 0,
    Sunday = 1,
    Monday = 2,
    Tuesday = 4,
    Wednesday = 8,
    Thursday = 16,
    Friday = 32,
    Saturday = 64,
    DefaultSunThu = Sunday | Monday | Tuesday | Wednesday | Thursday
}
