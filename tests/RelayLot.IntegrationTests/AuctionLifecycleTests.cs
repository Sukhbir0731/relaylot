using Microsoft.EntityFrameworkCore;

using RelayLot.Domain.Entities;
using RelayLot.Domain.Enums;
using RelayLot.Engine.Application;

namespace RelayLot.IntegrationTests;

public sealed class AuctionLifecycleTests(
    PostgreSqlFixture fixture)
    : IClassFixture<PostgreSqlFixture>
{
    [Fact]
    public async Task ScheduledAuction_OpensWhenDue()
    {
        var now = DateTimeOffset.UtcNow;

        var auction = await SeedAuctionAsync(
            now.AddMinutes(-10),
            now.AddMinutes(30));

        var changes = await ProcessDueAsync();

        var change = Assert.Single(
            changes, x => x.AuctionId == auction.Id);

        Assert.Equal(AuctionStatus.Open, change.Status);

        await using var db = fixture.CreateDbContext();

        var persisted = await db.Auctions
            .SingleAsync(x => x.Id == auction.Id);

        Assert.Equal(AuctionStatus.Open, persisted.Status);
        Assert.Equal(1L, persisted.Version);
    }

    [Fact]
    public async Task ExpiredAuction_ClosesWithWinner()
    {
        var now = DateTimeOffset.UtcNow;

        var auction = await SeedAuctionAsync(
            now.AddMinutes(-30),
            now.AddMinutes(-10),
            withBid: true);

        var changes = await ProcessDueAsync();

        var change = Assert.Single(
            changes, x => x.AuctionId == auction.Id);

        Assert.Equal(AuctionStatus.Closed, change.Status);

        await using var db = fixture.CreateDbContext();

        var persisted = await db.Auctions
            .SingleAsync(x => x.Id == auction.Id);

        Assert.Equal(AuctionStatus.Closed, persisted.Status);
        Assert.NotNull(persisted.WinnerId);
        Assert.Equal(auction.HighestBidderId, persisted.WinnerId);
        Assert.Equal(auction.Version + 1, persisted.Version);
    }

    [Fact]
    public async Task MissedAuction_ClosesWithoutOpening()
    {
        var now = DateTimeOffset.UtcNow;

        var auction = await SeedAuctionAsync(
            now.AddHours(-2),
            now.AddHours(-1));

        var changes = await ProcessDueAsync();

        var change = Assert.Single(
            changes, x => x.AuctionId == auction.Id);

        Assert.Equal(AuctionStatus.Closed, change.Status);

        await using var db = fixture.CreateDbContext();

        var persisted = await db.Auctions
            .SingleAsync(x => x.Id == auction.Id);

        Assert.Equal(AuctionStatus.Closed, persisted.Status);
        Assert.Null(persisted.WinnerId);
        Assert.Equal(1L, persisted.Version);
    }

    [Fact]
    public async Task LockedAuction_IsSkippedUntilLockReleased()
    {
        var now = DateTimeOffset.UtcNow;

        var auction = await SeedAuctionAsync(
            now.AddMinutes(-10),
            now.AddMinutes(30));

        await using var lockDb = fixture.CreateDbContext();

        await using var transaction =
            await lockDb.Database.BeginTransactionAsync();

        // Hold the row lock to simulate another engine
        // instance processing the same auction.
        await lockDb.Auctions
            .FromSqlInterpolated($"""
                SELECT * FROM auctions
                WHERE id = {auction.Id}
                FOR UPDATE
                """)
            .ToListAsync();

        var firstPass = await ProcessDueAsync();

        Assert.DoesNotContain(
            firstPass, x => x.AuctionId == auction.Id);

        await transaction.RollbackAsync();

        // The next polling cycle should pick it up.
        var secondPass = await ProcessDueAsync();

        var change = Assert.Single(
            secondPass, x => x.AuctionId == auction.Id);

        Assert.Equal(AuctionStatus.Open, change.Status);
    }

    private async Task<IReadOnlyList<AuctionLifecycleChange>>
        ProcessDueAsync()
    {
        await using var db = fixture.CreateDbContext();

        var lifecycle = new AuctionLifecycle(db);

        return await lifecycle.ProcessDueAsync(
            CancellationToken.None);
    }

    private async Task<Auction> SeedAuctionAsync(
        DateTimeOffset startsAt,
        DateTimeOffset endsAt,
        bool withBid = false)
    {
        await using var db = fixture.CreateDbContext();

        var item = new AuctionItem(
            "Test laboratory equipment",
            "Equipment used for lifecycle integration tests",
            "Lab Equipment",
            "Used");

        var auction = new Auction(
            item.Id,
            10_000,
            500,
            startsAt,
            endsAt);

        db.AuctionItems.Add(item);
        db.Auctions.Add(auction);

        if (withBid)
        {
            var bidder = new User(
                $"bidder-{Guid.NewGuid():N}@relaylot.test",
                "Test Bidder",
                "test-password-hash",
                UserRole.Bidder,
                startsAt.AddDays(-1));

            db.Users.Add(bidder);

            Assert.True(auction.TryOpen(startsAt));

            var bidTime = startsAt.AddMinutes(1);

            Assert.Equal(
                BidDecision.Accepted,
                auction.TryAcceptBid(
                    bidder.Id, 10_000, bidTime));

            db.Bids.Add(new Bid(
                auction.Id,
                bidder.Id,
                Guid.NewGuid(),
                10_000,
                auction.Version,
                bidTime));
        }

        await db.SaveChangesAsync();

        return auction;
    }
}