namespace HrManagement.Domain.Calculators;

public static class LeaveEntitlementCalculator
{
    /// <summary>
    /// Pro-rates annual leave entitlement by join month in the join year.
    /// </summary>
    public static decimal CalculateAnnualEntitlement(int annualEntitlementDays, DateOnly joinDate, int targetYear)
    {
        if (annualEntitlementDays <= 0 || targetYear < joinDate.Year)
            return 0m;

        if (targetYear > joinDate.Year)
            return annualEntitlementDays;

        var remainingMonths = 13 - joinDate.Month;
        return Math.Round(annualEntitlementDays * remainingMonths / 12m, 2, MidpointRounding.AwayFromZero);
    }

    public static decimal CalculateCarryForward(decimal previousYearRemainingDays, int carryForwardLimit)
    {
        if (carryForwardLimit <= 0 || previousYearRemainingDays <= 0m)
            return 0m;

        return Math.Min(previousYearRemainingDays, carryForwardLimit);
    }
}
