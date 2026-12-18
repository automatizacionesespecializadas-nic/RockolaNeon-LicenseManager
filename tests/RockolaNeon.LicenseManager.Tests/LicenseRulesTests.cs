using Xunit;
using RockolaNeon.LicenseManager.Services;

namespace RockolaNeon.LicenseManager.Tests;

public sealed class LicenseRulesTests
{
    [Fact]
    public void RentalEndDate_UsesCalendarMonths_AndClampsMonthEnd()
    {
        var end = LicenseRules.CalculateRentalEndDate(new DateOnly(2027, 1, 31), 1);
        Assert.Equal(new DateOnly(2027, 2, 28), end);
    }

    [Fact]
    public void RentalEndDate_HandlesLeapYear()
    {
        var end = LicenseRules.CalculateRentalEndDate(new DateOnly(2028, 1, 31), 1);
        Assert.Equal(new DateOnly(2028, 2, 29), end);
    }

    [Fact]
    public void GracePeriod_IncludesExpiryDateAndThreeFollowingDays()
    {
        var expiry = new DateOnly(2026, 12, 18);
        Assert.True(LicenseRules.IsWithinGracePeriod(expiry, expiry));
        Assert.True(LicenseRules.IsWithinGracePeriod(expiry, expiry.AddDays(1)));
        Assert.True(LicenseRules.IsWithinGracePeriod(expiry, expiry.AddDays(2)));
        Assert.True(LicenseRules.IsWithinGracePeriod(expiry, expiry.AddDays(3)));
    }

    [Fact]
    public void GracePeriod_RejectsFourthDayAfterExpiry()
    {
        var expiry = new DateOnly(2026, 12, 18);
        Assert.False(LicenseRules.IsWithinGracePeriod(expiry, expiry.AddDays(4)));
    }

    [Fact]
    public void Renewal_AddsMonthsToCurrentEndDate()
    {
        var nextEnd = LicenseRules.CalculateRenewalEndDate(new DateOnly(2027, 1, 31), 1);
        Assert.Equal(new DateOnly(2027, 2, 28), nextEnd);
    }
}
