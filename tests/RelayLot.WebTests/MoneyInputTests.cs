using System.Globalization;
using RelayLot.Web.Services;
using Xunit;

namespace RelayLot.WebTests;

public sealed class MoneyInputTests
{
    [Theory]
    [InlineData("10.50", 1050L)]
    [InlineData("0.01", 1L)]
    [InlineData("1000000000", 100000000000L)]
    public void ValidAmount_ConvertsExactly(
        string value,
        long expectedCents)
    {
        var amount = decimal.Parse(
            value,
            CultureInfo.InvariantCulture);

        var result = MoneyInput.TryToCents(
            amount,
            out var cents);

        Assert.True(result);
        Assert.Equal(expectedCents, cents);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("10.555")]
    [InlineData("1000000000.01")]
    public void InvalidAmount_IsRejected(string value)
    {
        var amount = decimal.Parse(
            value,
            CultureInfo.InvariantCulture);

        Assert.False(MoneyInput.TryToCents(
            amount,
            out _));
    }
}