using Microsoft.EntityFrameworkCore;
using RelayLot.Domain.Entities;
using RelayLot.Domain.Enums;
using RelayLot.Engine.Application;

namespace RelayLot.IntegrationTests;

public sealed class AuctionAdministrationTests(
    PostgreSqlFixture fixture)
    : IClassFixture<PostgreSqlFixture>
{
    [Fact]
    public async Task CreateAuction_PersistsItemAndAuction()
    {
        var command = CreateCommand();

        var created = await CreateAsync(command);

        await using var db = fixture.CreateDbContext();

        var auction = await db.Auctions
            .SingleAsync(x => x.Id == created.Auction.Id);

        var item = await db.AuctionItems
            .SingleAsync(x => x.Id == auction.ItemId);

        Assert.Equal(command.Title, item.Title);
        Assert.Equal(command.StartingPriceCents,
            auction.StartingPriceCents);

        Assert.Equal(AuctionStatus.Scheduled, auction.Status);
        Assert.Equal(0L, auction.Version);
    }

    [Fact]
    public async Task PastStartTime_IsRejected()
    {
        var command = CreateCommand() with
        {
            StartsAt = DateTimeOffset.UtcNow.AddMinutes(-10)
        };

        await Assert.ThrowsAsync<ArgumentException>(
            () => CreateAsync(command));

        await using var db = fixture.CreateDbContext();

        Assert.False(await db.AuctionItems
            .AnyAsync(x => x.Title == command.Title));
    }

    [Fact]
    public async Task NegativeStartingPrice_IsRejected()
    {
        var command = CreateCommand() with
        {
            StartingPriceCents = -1
        };

        await Assert.ThrowsAnyAsync<ArgumentException>(
            () => CreateAsync(command));

        await using var db = fixture.CreateDbContext();

        Assert.False(await db.AuctionItems
            .AnyAsync(x => x.Title == command.Title));
    }

    [Fact]
    public async Task ScheduledAuction_CanBeCancelled()
    {
        var created = await CreateAsync(CreateCommand());

        var result = await CancelAsync(created.Auction.Id);

        Assert.Equal(
            AuctionCancellationStatus.Cancelled,
            result.Status);

        await using var db = fixture.CreateDbContext();

        var persisted = await db.Auctions
            .SingleAsync(x => x.Id == created.Auction.Id);

        Assert.Equal(AuctionStatus.Cancelled, persisted.Status);
        Assert.Equal(1L, persisted.Version);
    }

    [Fact]
    public async Task OpenAuction_CannotBeCancelled()
    {
        var auctionId = await SeedOpenAuctionAsync();

        var result = await CancelAsync(auctionId);

        Assert.Equal(
            AuctionCancellationStatus.NotEligible,
            result.Status);

        await using var db = fixture.CreateDbContext();

        var persisted = await db.Auctions
            .SingleAsync(x => x.Id == auctionId);

        Assert.Equal(AuctionStatus.Open, persisted.Status);
    }

    [Fact]
    public async Task ConcurrentCancellation_UpdatesVersionOnlyOnce()
    {
        var created = await CreateAsync(CreateCommand());

        // Use separate contexts to imitate two engine instances.
        var results = await Task.WhenAll(
            CancelAsync(created.Auction.Id),
            CancelAsync(created.Auction.Id));

        Assert.All(results, result =>
        {
            Assert.Equal(
                AuctionCancellationStatus.Cancelled,
                result.Status);

            Assert.NotNull(result.Auction);
            Assert.Equal(1L, result.Auction.Auction.Version);
        });

        await using var db = fixture.CreateDbContext();

        var persisted = await db.Auctions
            .SingleAsync(x => x.Id == created.Auction.Id);

        Assert.Equal(AuctionStatus.Cancelled, persisted.Status);
        Assert.Equal(1L, persisted.Version);
    }

    [Fact]
    public async Task UnknownAuction_ReturnsNotFound()
    {
        var result = await CancelAsync(Guid.NewGuid());

        Assert.Equal(
            AuctionCancellationStatus.NotFound,
            result.Status);

        Assert.Null(result.Auction);
    }

    private async Task<AuctionDetails> CreateAsync(
        CreateAuctionCommand command)
    {
        await using var db = fixture.CreateDbContext();

        var administration = new AuctionAdministration(db);

        return await administration.CreateAsync(
            command,
            CancellationToken.None);
    }

    private async Task<AuctionCancellationResult> CancelAsync(
        Guid auctionId)
    {
        await using var db = fixture.CreateDbContext();

        var administration = new AuctionAdministration(db);

        return await administration.CancelAsync(
            auctionId,
            CancellationToken.None);
    }

    private async Task<Guid> SeedOpenAuctionAsync()
    {
        await using var db = fixture.CreateDbContext();

        var now = DateTimeOffset.UtcNow;

        var item = new AuctionItem(
            $"Open equipment {Guid.NewGuid():N}",
            "Equipment for administration testing",
            "Lab Equipment",
            "Used");

        var auction = new Auction(
            item.Id,
            10_000,
            500,
            now.AddMinutes(-10),
            now.AddMinutes(30));

        Assert.True(auction.TryOpen(now));

        db.AuctionItems.Add(item);
        db.Auctions.Add(auction);

        await db.SaveChangesAsync();

        return auction.Id;
    }

    private static CreateAuctionCommand CreateCommand()
    {
        var now = DateTimeOffset.UtcNow;

        return new CreateAuctionCommand(
            $"Test equipment {Guid.NewGuid():N}",
            "Equipment for administration integration tests",
            "Lab Equipment",
            "Refurbished",
            35_000,
            1_500,
            now.AddMinutes(30),
            now.AddHours(2));
    }
}