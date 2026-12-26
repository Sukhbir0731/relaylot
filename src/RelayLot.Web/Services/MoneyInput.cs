namespace RelayLot.Web.Services;

public static class MoneyInput
{
    private const long MaxAmountCents = 100_000_000_000L;

    public static bool TryToCents(
        decimal amount,
        out long cents)
    {
        cents = 0;

        if (amount <= 0 ||
            amount > MaxAmountCents / 100m)
        {
            return false;
        }

        var scaled = amount * 100m;

        // Reject amounts containing fractions of a cent.
        if (scaled != decimal.Truncate(scaled))
        {
            return false;
        }

        cents = decimal.ToInt64(scaled);

        return true;
    }
}