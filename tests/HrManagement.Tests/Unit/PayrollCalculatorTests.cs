using FluentAssertions;
using HrManagement.Domain.Calculators;

namespace HrManagement.Tests.Unit;

public class PayrollCalculatorTests
{
    [Fact]
    public void FullMonth_NoDeductions_WithOvertime_CalculatesCorrectNetPay()
    {
        // Base = 22000, 22 working days => perDay = 1000, hourly = 125
        // 4h overtime => 4 * 125 * 1.5 = 750
        var result = PayrollCalculator.Calculate(new PayrollCalculationInput(
            BaseSalary: 22000m,
            Allowances: 3000m,
            TotalWorkingDaysInMonth: 22,
            EligibleWorkingDays: 22,
            AbsentDays: 0,
            UnpaidLeaveDays: 0m,
            LateArrivals: 2, // under 3 => 0 penalty
            TotalOvertimeMinutes: 240));

        result.PerDayRate.Should().Be(1000m);
        result.ProRatedBase.Should().Be(22000m);
        result.ProRatedAllowances.Should().Be(3000m);
        result.OvertimeHours.Should().Be(4m);
        result.OvertimePay.Should().Be(750m);
        result.LatePenaltyDays.Should().Be(0);
        result.TotalDeductions.Should().Be(0m);
        result.NetPay.Should().Be(25750m);
    }

    [Fact]
    public void MidMonthJoiner_WithAbsentUnpaidAndThreeLates_DeductsCorrectly()
    {
        // Base = 20000, Allowances = 4000, 20 working days => perDay = 1000
        // Eligible = 10 days => proRatedBase = 10000, proRatedAllowances = 2000
        // 1 absent (1000) + 0.5 unpaid (500) + 3 lates = 1 penalty day (1000) => deductions = 2500
        var result = PayrollCalculator.Calculate(new PayrollCalculationInput(
            BaseSalary: 20000m,
            Allowances: 4000m,
            TotalWorkingDaysInMonth: 20,
            EligibleWorkingDays: 10,
            AbsentDays: 1,
            UnpaidLeaveDays: 0.5m,
            LateArrivals: 3,
            TotalOvertimeMinutes: 0));

        result.ProRatedBase.Should().Be(10000m);
        result.ProRatedAllowances.Should().Be(2000m);
        result.LatePenaltyDays.Should().Be(1);
        result.TotalDeductions.Should().Be(2500m);
        result.NetPay.Should().Be(9500m);
    }

    [Fact]
    public void DeductionsExceedingGross_ClampsNetPayToZero()
    {
        var result = PayrollCalculator.Calculate(new PayrollCalculationInput(
            BaseSalary: 10000m,
            Allowances: 0m,
            TotalWorkingDaysInMonth: 20,
            EligibleWorkingDays: 5,
            AbsentDays: 10,
            UnpaidLeaveDays: 5m,
            LateArrivals: 6,
            TotalOvertimeMinutes: 0));

        result.NetPay.Should().Be(0m);
    }
}
