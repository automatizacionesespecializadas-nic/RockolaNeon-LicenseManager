namespace RockolaNeon.LicenseManager.Services;

public static class LicenseRules
{
    public static DateOnly CalculateRentalEndDate(DateOnly startDate, int months)
    {
        if (months < 1 || months > 120)
            throw new ArgumentOutOfRangeException(nameof(months), "La renta debe ser de 1 a 120 meses.");

        return startDate.AddMonths(months);
    }

    public static bool IsWithinGracePeriod(DateOnly endDate, DateOnly today)
        => today <= endDate.AddDays(3);

    public static DateOnly CalculateRenewalEndDate(
        DateOnly currentEndDate,
        int additionalMonths)
        => CalculateRentalEndDate(currentEndDate, additionalMonths);

    public static DateOnly CalculateNewRentalEndDate(
        DateOnly newStartDate,
        int months)
        => CalculateRentalEndDate(newStartDate, months);
}
