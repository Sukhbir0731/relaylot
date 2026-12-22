using Microsoft.EntityFrameworkCore;

using RelayLot.Domain.Entities;
using RelayLot.Domain.Enums;
using RelayLot.Engine.Application;

using Xunit;

namespace RelayLot.IntegrationTests;

public sealed class BidProcessorTests(PostgreSqlFixture fixture)
    : IClassFixture<PostgreSqlFixture>
{
    [Fact]
    public async Task ConcurrentEqualBids_OnlyOneShouldBeAccepted()
    {
        var scenario = await CreateAuctionAsync();

        var start = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously);

        var first = SubmitBidAsync(
            scenario.AuctionId,
            scenario.AliceId,
            Guid.NewGuid(),
            10000,
            start.Task);

        var second = SubmitBidAsync(
            scenario.AuctionId,
            scenario.BobId,
            Guid.NewGuid(),
            10000,
            start.Task);

        start.SetResult(true);

        var results = await Task.WhenAll(first, second);

        var accepted = Assert.Single(
            results, x => x.Status == BidProcessingStatus.Accepted);

        Assert.Single(
            results, x => x.Decision == BidDecision.BelowMinimumBid);

        await using var db = fixture.CreateDbContext();

        var auction = await db.Auctions.SingleAsync(
            x => x.Id == scenario.AuctionId);

        var bids = await db.Bids
            .Where(x => x.AuctionId == scenario.AuctionId)
            .ToListAsync();

        Assert.Single(bids);
        Assert.Equal(10000L, auction.CurrentPriceCents);

        Assert.Equal<Guid?>(
            accepted.AcceptedBid!.Bid.BidderId,
            auction.HighestBidderId);
    }

    [Fact]
    public async Task DuplicateRequest_ShouldReturnOriginalBid()
    {
        var scenario = await CreateAuctionAsync();
        var requestId = Guid.NewGuid();

        var start = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously);

        var first = SubmitBidAsync(
            scenario.AuctionId,
            scenario.AliceId,
            requestId,
            10000,
            start.Task);

        var second = SubmitBidAsync(
            scenario.AuctionId,
            scenario.AliceId,
            requestId,
            10000,
            start.Task);

        start.SetResult(true);

        var results = await Task.WhenAll(first, second);

        Assert.All(results, result =>
            Assert.Equal(
                BidProcessingStatus.Accepted,
                result.Status));

        Assert.Single(results, x => x.Replayed);

        Assert.Equal(
            results[0].AcceptedBid!.Bid.Id,
            results[1].AcceptedBid!.Bid.Id);

        await using var db = fixture.CreateDbContext();

        var bidCount = await db.Bids.CountAsync(
            x => x.AuctionId == scenario.AuctionId);

        Assert.Equal(1, bidCount);
    }

    [Fact]
    public async Task ReusedRequestId_WithDifferentAmount_ShouldFail()
    {
        var scenario = await CreateAuctionAsync();
        var requestId = Guid.NewGuid();

        var first = await SubmitBidAsync(
            scenario.AuctionId,
            scenario.AliceId,
            requestId,
            10000);

        var second = await SubmitBidAsync(
            scenario.AuctionId,
            scenario.AliceId,
            requestId,
            12000);

        Assert.Equal(
            BidProcessingStatus.Accepted,
            first.Status);

        Assert.Equal(
            BidProcessingStatus.RequestConflict,
            second.Status);

        await using var db = fixture.CreateDbContext();

        var bidCount = await db.Bids.CountAsync(
            x => x.AuctionId == scenario.AuctionId);

        Assert.Equal(1, bidCount);
    }

    [Fact]
    public async Task ExpiredAuction_ShouldRejectBid()
    {
        var scenario = await CreateAuctionAsync(expired: true);

        var result = await SubmitBidAsync(
            scenario.AuctionId,
            scenario.AliceId,
            Guid.NewGuid(),
            10000);

        Assert.Equal(
            BidProcessingStatus.Rejected,
            result.Status);

        Assert.Equal<BidDecision?>(
            BidDecision.AuctionEnded,
            result.Decision);

        await using var db = fixture.CreateDbContext();

        var auction = await db.Auctions.SingleAsync(
            x => x.Id == scenario.AuctionId);

        Assert.Equal(AuctionStatus.Closed, auction.Status);

        Assert.False(await db.Bids.AnyAsync(
            x => x.AuctionId == scenario.AuctionId));
    }

    private async Task<BidProcessingResult> SubmitBidAsync(
        Guid auctionId,
        Guid bidderId,
        Guid requestId,
        long amountCents,
        Task? startSignal = null)
    {
        if (startSignal is not null)
        {
            await startSignal;
        }

        // Each request gets its own context, just like separate clients.
        await using var db = fixture.CreateDbContext();

        var processor = new BidProcessor(db);

        return await processor.PlaceBidAsync(
            auctionId,
            bidderId,
            requestId,
            amountCents,
            CancellationToken.None);
    }

    private async Task<(Guid AuctionId, Guid AliceId, Guid BobId)>
        CreateAuctionAsync(bool expired = false)
    {
        await using var db = fixture.CreateDbContext();

        var now = DateTimeOffset.UtcNow;
        var suffix = Guid.NewGuid().ToString("N");

        var alice = new User(
            $"alice-{suffix}@relaylot.test",
            "Alice",
            "unused-test-hash",
            UserRole.Bidder,
            now);

        var bob = new User(
            $"bob-{suffix}@relaylot.test",
            "Bob",
            "unused-test-hash",
            UserRole.Bidder,
            now);

        var item = new AuctionItem(
            "Test Oscilloscope",
            "Fixture used for bidding tests.",
            "Electronics",
            "Refurbished");

        var startsAt = now.AddMinutes(-10);

        var endsAt = expired
            ? now.AddMinutes(-1)
            : now.AddMinutes(10);

        var auction = new Auction(
            item.Id,
            10000,
            1000,
            startsAt,
            endsAt);

        auction.TryOpen(startsAt);

        db.AddRange(alice, bob, item, auction);

        await db.SaveChangesAsync();

        return (auction.Id, alice.Id, bob.Id);
    }
}