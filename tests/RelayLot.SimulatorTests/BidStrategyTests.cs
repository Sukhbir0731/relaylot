using Google.Protobuf.WellKnownTypes;
using RelayLot.Contracts.V1;
using RelayLot.Simulator.Strategies;
using Xunit;

namespace RelayLot.SimulatorTests;

public sealed class BidStrategyTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private const string BidderId = "test-bidder";

    private static BidderProfile Profile => new(
        "bidder01@relaylot.test",
        BidderBehavior.Competitive,
        15000,
        100_000,
        0.80,
        3,
        7);

    private static AuctionSnapshot CreateAuction()
    {
        return new AuctionSnapshot
        {
            AuctionId = Guid.NewGuid().ToString(),
            Status = AuctionState.Open,
            StartingPriceCents = 50_000,
            CurrentPriceCents = 50_000,
            MinimumIncrementCents = 2_500,
            MinimumNextBidCents = 52_500,
            EndsAt = Timestamp.FromDateTimeOffset(
                Now.AddMinutes(5))
        };
    }

    [Fact]
    public void EligibleAuction_ReturnsMinimumNextBid()
    {
        var auction = CreateAuction();

        var result = BidStrategy.Propose(
            auction, BidderId, Profile, Now, 0.10);

        Assert.Equal(52_500L, result);
    }

    [Theory]
    [InlineData(AuctionState.Scheduled)]
    [InlineData(AuctionState.Closed)]
    [InlineData(AuctionState.Cancelled)]
    public void NonOpenAuction_ReturnsNoBid(AuctionState status)
    {
        var auction = CreateAuction();
        auction.Status = status;

        var result = BidStrategy.Propose(
            auction, BidderId, Profile, Now, 0.10);

        Assert.Null(result);
    }

    [Fact]
    public void ExpiredAuction_ReturnsNoBid()
    {
        var auction = CreateAuction();

        auction.EndsAt = Timestamp.FromDateTimeOffset(
            Now.AddSeconds(-1));

        var result = BidStrategy.Propose(
            auction, BidderId, Profile, Now, 0.10);

        Assert.Null(result);
    }

    [Fact]
    public void AlreadyLeading_ReturnsNoBid()
    {
        var auction = CreateAuction();
        auction.HighestBidderId = BidderId;

        var result = BidStrategy.Propose(
            auction, BidderId, Profile, Now, 0.10);

        Assert.Null(result);
    }

    [Fact]
    public void BidExceedsValuation_ReturnsNoBid()
    {
        var auction = CreateAuction();

        auction.MinimumNextBidCents = 80_000;

        var result = BidStrategy.Propose(
            auction, BidderId, Profile, Now, 0.10);

        Assert.Null(result);
    }

    [Fact]
    public void BidExceedsAbsoluteLimit_ReturnsNoBid()
    {
        var auction = CreateAuction();

        var profile = Profile with
        {
            MaxBidCents = 51_000
        };

        var result = BidStrategy.Propose(
            auction, BidderId, profile, Now, 0.10);

        Assert.Null(result);
    }

    [Fact]
    public void BidProbabilityNotMet_ReturnsNoBid()
    {
        var result = BidStrategy.Propose(
            CreateAuction(), BidderId, Profile, Now, 0.95);

        Assert.Null(result);
    }

    [Fact]
    public void LastMinuteBidder_WaitsBeforeDeadline()
    {
        var profile = Profile with
        {
            Behavior = BidderBehavior.LastMinute
        };

        var result = BidStrategy.Propose(
            CreateAuction(), BidderId, profile, Now, 0.10);

        Assert.Null(result);
    }

    [Fact]
    public void LastMinuteBidder_BidsNearDeadline()
    {
        var auction = CreateAuction();

        auction.EndsAt = Timestamp.FromDateTimeOffset(
            Now.AddSeconds(45));

        var profile = Profile with
        {
            Behavior = BidderBehavior.LastMinute
        };

        var result = BidStrategy.Propose(
            auction, BidderId, profile, Now, 0.10);

        Assert.Equal(52_500L, result);
    }

    [Fact]
    public void BidExactlyAtValuation_IsAllowed()
    {
        var auction = CreateAuction();

        auction.MinimumNextBidCents = 75_000;

        var result = BidStrategy.Propose(
            auction, BidderId, Profile, Now, 0.10);

        Assert.Equal(75_000L, result);
    }
}