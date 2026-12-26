using RelayLot.Contracts.V1;

namespace RelayLot.Simulator.Strategies;

public static class BidStrategy
{
    private static readonly TimeSpan LastMinuteWindow =
        TimeSpan.FromSeconds(90);

    public static long? Propose(
        AuctionSnapshot auction,
        string bidderId,
        BidderProfile profile,
        DateTimeOffset now,
        double roll)
    {
        if (auction.Status != AuctionState.Open ||
            auction.EndsAt is null)
        {
            return null;
        }

        var remaining = auction.EndsAt.ToDateTimeOffset() - now;

        if (remaining <= TimeSpan.Zero)
        {
            return null;
        }

        // No reason to raise our own winning bid.
        if (auction.HighestBidderId == bidderId)
        {
            return null;
        }

        if (profile.Behavior == BidderBehavior.LastMinute &&
            remaining > LastMinuteWindow)
        {
            return null;
        }

        if (roll >= profile.BidProbability)
        {
            return null;
        }

        var valuation = decimal.Floor(
            auction.StartingPriceCents *
            (decimal)profile.ValuationBasisPoints / 10_000m);

        var limit = (long)Math.Min(
            valuation,
            profile.MaxBidCents);

        var minimumBid = auction.MinimumNextBidCents;

        if (minimumBid <= 0 || minimumBid > limit)
        {
            return null;
        }

        return minimumBid;
    }
}