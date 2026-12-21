using RelayLot.Domain.Entities;
using RelayLot.Domain.Enums;
using Xunit;

namespace RelayLot.UnitTests;

public class AuctionTests
{
    private static readonly DateTimeOffset StartTime =
        new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);

    private static readonly DateTimeOffset EndTime =
        StartTime.AddHours(1);

    private static Auction CreateAuction()
    {
        return new Auction(
            Guid.NewGuid(),
            10000,
            1000,
            StartTime,
            EndTime);
    }

    private static Auction CreateOpenAuction()
    {
        var auction = CreateAuction();
        auction.TryOpen(StartTime);

        return auction;
    }

    [Fact]
    public void NewAuction_ShouldBeScheduled()
    {
        var auction = CreateAuction();

        Assert.Equal(AuctionStatus.Scheduled, auction.Status);
        Assert.Equal(10000L, auction.CurrentPriceCents);
        Assert.Equal(0L, auction.Version);
        Assert.Null(auction.HighestBidderId);
    }

    [Fact]
    public void Open_BeforeStartTime_ShouldFail()
    {
        var auction = CreateAuction();

        var result = auction.TryOpen(StartTime.AddMinutes(-1));

        Assert.False(result);
        Assert.Equal(AuctionStatus.Scheduled, auction.Status);
    }

    [Fact]
    public void Open_AtStartTime_ShouldSucceed()
    {
        var auction = CreateAuction();

        var result = auction.TryOpen(StartTime);

        Assert.True(result);
        Assert.Equal(AuctionStatus.Open, auction.Status);
        Assert.Equal(1L, auction.Version);
    }

    [Fact]
    public void FirstBid_AtStartingPrice_ShouldBeAccepted()
    {
        var auction = CreateOpenAuction();
        var bidderId = Guid.NewGuid();

        var decision = auction.TryAcceptBid(
            bidderId, 10000, StartTime);

        Assert.Equal(BidDecision.Accepted, decision);
        Assert.Equal(10000L, auction.CurrentPriceCents);
        Assert.Equal<Guid?>(bidderId, auction.HighestBidderId);
        Assert.Equal(2L, auction.Version);
    }

    [Fact]
    public void FirstBid_BelowStartingPrice_ShouldBeRejected()
    {
        var auction = CreateOpenAuction();

        var decision = auction.TryAcceptBid(
            Guid.NewGuid(), 9000, StartTime);

        Assert.Equal(BidDecision.BelowMinimumBid, decision);
        Assert.Null(auction.HighestBidderId);
        Assert.Equal(1L, auction.Version);
    }

    [Fact]
    public void SubsequentBid_BelowMinimumIncrement_ShouldBeRejected()
    {
        var auction = CreateOpenAuction();

        auction.TryAcceptBid(Guid.NewGuid(), 10000, StartTime);

        var decision = auction.TryAcceptBid(
            Guid.NewGuid(), 10500, StartTime);

        Assert.Equal(BidDecision.BelowMinimumBid, decision);
        Assert.Equal(10000L, auction.CurrentPriceCents);
    }

    [Fact]
    public void SubsequentBid_MeetingMinimumIncrement_ShouldBeAccepted()
    {
        var auction = CreateOpenAuction();
        var secondBidder = Guid.NewGuid();

        auction.TryAcceptBid(Guid.NewGuid(), 10000, StartTime);

        var decision = auction.TryAcceptBid(
            secondBidder, 11000, StartTime);

        Assert.Equal(BidDecision.Accepted, decision);
        Assert.Equal(11000L, auction.CurrentPriceCents);
        Assert.Equal<Guid?>(secondBidder, auction.HighestBidderId);
    }

    [Theory]
    [InlineData(0L)]
    [InlineData(-100L)]
    [InlineData(Auction.MaxAmountCents + 1)]
    public void Bid_WithInvalidAmount_ShouldBeRejected(long amount)
    {
        var auction = CreateOpenAuction();

        var decision = auction.TryAcceptBid(
            Guid.NewGuid(), amount, StartTime);

        Assert.Equal(BidDecision.InvalidAmount, decision);
    }

    [Fact]
    public void Bid_AtEndTime_ShouldBeRejected()
    {
        var auction = CreateOpenAuction();

        var decision = auction.TryAcceptBid(
            Guid.NewGuid(), 10000, EndTime);

        Assert.Equal(BidDecision.AuctionEnded, decision);
    }

    [Fact]
    public void Close_BeforeEndTime_ShouldFail()
    {
        var auction = CreateOpenAuction();

        var result = auction.TryClose(EndTime.AddMinutes(-1));

        Assert.False(result);
        Assert.Equal(AuctionStatus.Open, auction.Status);
    }

    [Fact]
    public void Close_WithAcceptedBid_ShouldAssignWinner()
    {
        var auction = CreateOpenAuction();
        var bidderId = Guid.NewGuid();

        auction.TryAcceptBid(bidderId, 10000, StartTime);

        var result = auction.TryClose(EndTime);

        Assert.True(result);
        Assert.Equal(AuctionStatus.Closed, auction.Status);
        Assert.Equal<Guid?>(bidderId, auction.WinnerId);
    }

    [Fact]
    public void Close_WithoutBids_ShouldNotAssignWinner()
    {
        var auction = CreateOpenAuction();

        auction.TryClose(EndTime);

        Assert.Equal(AuctionStatus.Closed, auction.Status);
        Assert.Null(auction.WinnerId);
    }

    [Fact]
    public void Close_ExpiredScheduledAuction_ShouldSucceed()
    {
        var auction = CreateAuction();

        var result = auction.TryClose(EndTime);

        Assert.True(result);
        Assert.Equal(AuctionStatus.Closed, auction.Status);
    }

    [Fact]
    public void Cancel_ScheduledAuction_ShouldSucceed()
    {
        var auction = CreateAuction();

        var result = auction.TryCancel(StartTime.AddMinutes(-10));

        Assert.True(result);
        Assert.Equal(AuctionStatus.Cancelled, auction.Status);
    }

    [Fact]
    public void Cancel_OpenAuction_ShouldFail()
    {
        var auction = CreateOpenAuction();

        var result = auction.TryCancel(StartTime);

        Assert.False(result);
        Assert.Equal(AuctionStatus.Open, auction.Status);
    }
}