using System.Globalization;
using Google.Protobuf.WellKnownTypes;
using MudBlazor;
using RelayLot.Contracts.V1;

namespace RelayLot.Web.Services;

public static class AuctionPresentation
{
    private static readonly CultureInfo CurrencyCulture =
        CultureInfo.GetCultureInfo("en-US");

    public static string Price(long cents)
    {
        return (cents / 100m).ToString(
            "C",
            CurrencyCulture);
    }

    public static string DateUtc(Timestamp? timestamp)
    {
        return timestamp is null
            ? "Not available"
            : timestamp.ToDateTimeOffset()
                .ToUniversalTime()
                .ToString(
                    "MMM d, HH:mm 'UTC'",
                    CultureInfo.InvariantCulture);
    }

    public static string StatusLabel(AuctionState status)
    {
        return status switch
        {
            AuctionState.Open => "Open",
            AuctionState.Scheduled => "Scheduled",
            AuctionState.Closed => "Closed",
            AuctionState.Cancelled => "Cancelled",
            _ => "Unknown"
        };
    }

    public static Color StatusColor(AuctionState status)
    {
        return status switch
        {
            AuctionState.Open => Color.Success,
            AuctionState.Scheduled => Color.Info,
            AuctionState.Closed => Color.Default,
            AuctionState.Cancelled => Color.Error,
            _ => Color.Default
        };
    }
}