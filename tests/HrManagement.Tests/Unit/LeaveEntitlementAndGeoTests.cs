using FluentAssertions;
using HrManagement.Domain.Calculators;

namespace HrManagement.Tests.Unit;

public class LeaveEntitlementAndGeoTests
{
    [Fact]
    public void LeaveProRation_JoinInJuly_ReturnsHalfAnnualEntitlement()
    {
        var days = LeaveEntitlementCalculator.CalculateAnnualEntitlement(14, new DateOnly(2026, 7, 10), 2026);
        days.Should().Be(7m);
    }

    [Fact]
    public void LeaveProRation_SubsequentYear_ReturnsFullEntitlement()
    {
        var days = LeaveEntitlementCalculator.CalculateAnnualEntitlement(14, new DateOnly(2025, 7, 10), 2026);
        days.Should().Be(14m);
    }

    [Fact]
    public void CarryForward_RespectsLimitAndNonNegative()
    {
        LeaveEntitlementCalculator.CalculateCarryForward(10m, 5).Should().Be(5m);
        LeaveEntitlementCalculator.CalculateCarryForward(3m, 5).Should().Be(3m);
        LeaveEntitlementCalculator.CalculateCarryForward(-2m, 5).Should().Be(0m);
    }

    [Fact]
    public void GeoMath_HaversineDistance_IsAccurate()
    {
        // Dhaka Gulshan 2 to Banani (~1.3 km)
        var distance = GeoMath.CalculateDistanceMeters(23.7949, 90.4143, 23.7937, 90.4023);
        distance.Should().BeInRange(1150, 1350);

        GeoMath.IsWithinRadius(23.7949, 90.4143, 23.7950, 90.4144, 100).Should().BeTrue();
        GeoMath.IsWithinRadius(23.7949, 90.4143, 23.7937, 90.4023, 200).Should().BeFalse();
    }
}
