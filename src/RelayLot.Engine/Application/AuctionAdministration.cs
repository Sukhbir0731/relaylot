using System.Data;
using Microsoft.EntityFrameworkCore;
using RelayLot.Domain.Entities;
using RelayLot.Domain.Enums;
using RelayLot.Engine.Infrastructure.Persistence;

namespace RelayLot.Engine.Application;

public sealed record CreateAuctionCommand(
    string Title,
    string Description,
    string Category,
    string Condition,
    long StartingPriceCents,
    long MinimumIncrementCents,
    DateTimeOffset StartsAt,
    DateTimeOffset EndsAt);

public enum AuctionCancellationStatus
{
    Cancelled,
    NotFound,
    NotEligible
}

public sealed record AuctionCancellationResult(
    AuctionCancellationStatus Status,
    AuctionDetails? Auction = null);

public sealed class AuctionAdministration(AuctionDbContext db)
{
    public async Task<AuctionDetails> CreateAsync(
        CreateAuctionCommand command,
        CancellationToken cancellationToken)
    {
        var now = await db.Database
            .SqlQueryRaw<DateTimeOffset>(
                "SELECT clock_timestamp() AS \"Value\"")
            .SingleAsync(cancellationToken);

        if (command.StartsAt <= now)
        {
            throw new ArgumentException(
                "Auction start time must be in the future.",
                nameof(command.StartsAt));
        }

        var item = new AuctionItem(
            command.Title,
            command.Description,
            command.Category,
            command.Condition);

        var auction = new Auction(
            item.Id,
            command.StartingPriceCents,
            command.MinimumIncrementCents,
            command.StartsAt,
            command.EndsAt);

        db.AuctionItems.Add(item);
        db.Auctions.Add(auction);

        // Persist the item and its auction together.
        await db.SaveChangesAsync(cancellationToken);

        return new AuctionDetails(auction, item);
    }

    public async Task<AuctionCancellationResult> CancelAsync(
        Guid auctionId,
        CancellationToken cancellationToken)
    {
        await using var transaction =
            await db.Database.BeginTransactionAsync(
                IsolationLevel.ReadCommitted,
                cancellationToken);

        // Coordinate with the bidding engine and lifecycle worker.
        var auctions = await db.Auctions
            .FromSqlInterpolated($"""
                SELECT * FROM auctions
                WHERE id = {auctionId}
                FOR UPDATE
                """)
            .ToListAsync(cancellationToken);

        var auction = auctions.SingleOrDefault();

        if (auction is null)
        {
            return new AuctionCancellationResult(
                AuctionCancellationStatus.NotFound);
        }

        var item = await db.AuctionItems
            .AsNoTracking()
            .SingleAsync(
                x => x.Id == auction.ItemId,
                cancellationToken);

        var details = new AuctionDetails(auction, item);

        // Repeated cancellation requests should be harmless.
        if (auction.Status == AuctionStatus.Cancelled)
        {
            await transaction.CommitAsync(cancellationToken);

            return new AuctionCancellationResult(
                AuctionCancellationStatus.Cancelled,
                details);
        }

        var now = await db.Database
            .SqlQueryRaw<DateTimeOffset>(
                "SELECT clock_timestamp() AS \"Value\"")
            .SingleAsync(cancellationToken);

        if (!auction.TryCancel(now))
        {
            return new AuctionCancellationResult(
                AuctionCancellationStatus.NotEligible,
                details);
        }

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return new AuctionCancellationResult(
            AuctionCancellationStatus.Cancelled,
            details);
    }
}