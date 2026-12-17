namespace HrManagement.Domain.Calculators;

public sealed record PayrollCalculationInput(
    decimal BaseSalary,
    decimal Allowances,
    int TotalWorkingDaysInMonth,
    int EligibleWorkingDays,
    int AbsentDays,
    decimal UnpaidLeaveDays,
    int LateArrivals,
    int TotalOvertimeMinutes,
    decimal OvertimeMultiplier = 1.5m,
    decimal ShiftHoursPerDay = 8m);

public sealed record PayrollCalculationResult(
    decimal PerDayRate,
    decimal ProRatedBase,
    decimal ProRatedAllowances,
    decimal OvertimeHours,
    decimal OvertimePay,
    decimal GrossPay,
    decimal AbsentDeduction,
    decimal UnpaidLeaveDeduction,
    int LatePenaltyDays,
    decimal LateDeduction,
    decimal TotalDeductions,
    decimal NetPay);

public static class PayrollCalculator
{
    public static PayrollCalculationResult Calculate(PayrollCalculationInput input)
    {
        if (input.TotalWorkingDaysInMonth <= 0)
        {
            return new PayrollCalculationResult(0m, 0m, 0m, 0m, 0m, 0m, 0m, 0m, 0, 0m, 0m, 0m);
        }

        var perDayRate = input.BaseSalary / input.TotalWorkingDaysInMonth;
        var hourlyRate = input.ShiftHoursPerDay > 0m ? perDayRate / input.ShiftHoursPerDay : 0m;

        var proRateFactor = (decimal)Math.Clamp(input.EligibleWorkingDays, 0, input.TotalWorkingDaysInMonth)
                            / input.TotalWorkingDaysInMonth;

        var proRatedBase = Math.Round(input.BaseSalary * proRateFactor, 2, MidpointRounding.AwayFromZero);
        var proRatedAllowances = Math.Round(input.Allowances * proRateFactor, 2, MidpointRounding.AwayFromZero);

        var overtimeHours = Math.Round(input.TotalOvertimeMinutes / 60m, 2, MidpointRounding.AwayFromZero);
        var overtimePay = Math.Round(overtimeHours * hourlyRate * input.OvertimeMultiplier, 2, MidpointRounding.AwayFromZero);

        var absentDeduction = Math.Round(input.AbsentDays * perDayRate, 2, MidpointRounding.AwayFromZero);
        var unpaidLeaveDeduction = Math.Round(input.UnpaidLeaveDays * perDayRate, 2, MidpointRounding.AwayFromZero);
        var latePenaltyDays = input.LateArrivals / 3;
        var lateDeduction = Math.Round(latePenaltyDays * perDayRate, 2, MidpointRounding.AwayFromZero);

        var totalDeductions = absentDeduction + unpaidLeaveDeduction + lateDeduction;
        var grossPay = proRatedBase + proRatedAllowances + overtimePay;
        var netPay = Math.Max(0m, Math.Round(grossPay - totalDeductions, 2, MidpointRounding.AwayFromZero));

        return new PayrollCalculationResult(
            PerDayRate: Math.Round(perDayRate, 2, MidpointRounding.AwayFromZero),
            ProRatedBase: proRatedBase,
            ProRatedAllowances: proRatedAllowances,
            OvertimeHours: overtimeHours,
            OvertimePay: overtimePay,
            GrossPay: grossPay,
            AbsentDeduction: absentDeduction,
            UnpaidLeaveDeduction: unpaidLeaveDeduction,
            LatePenaltyDays: latePenaltyDays,
            LateDeduction: lateDeduction,
            TotalDeductions: totalDeductions,
            NetPay: netPay);
    }
}
