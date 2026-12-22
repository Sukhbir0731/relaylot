using System.Data;
using Microsoft.EntityFrameworkCore;
using RelayLot.Domain.Entities;
using RelayLot.Domain.Enums;
using RelayLot.Engine.Infrastructure.Persistence;

namespace RelayLot.Engine.Application;

public enum BidProcessingStatus
{
    Accepted,
    Rejected,
    AuctionNotFound,
    BidderNotEligible,
    RequestConflict
}

public sealed record BidProcessingResult(
    BidProcessingStatus Status,
    BidDecision? Decision = null,
    AuctionDetails? Auction = null,
    BidDetails? AcceptedBid = null,
    bool Replayed = false,
    bool StateChanged = false);

public sealed class BidProcessor(AuctionDbContext db)
{
    public async Task<BidProcessingResult> PlaceBidAsync(
        Guid auctionId,
        Guid bidderId,
        Guid requestId,
        long amountCents,
        CancellationToken cancellationToken)
    {
        if (requestId == Guid.Empty)
        {
            throw new ArgumentException(
                "A request ID is required.", nameof(requestId));
        }

        var bidder = await db.Users.AsNoTracking()
            .SingleOrDefaultAsync(
                x => x.Id == bidderId,
                cancellationToken);

        if (bidder is null || bidder.Role != UserRole.Bidder)
        {
            return new BidProcessingResult(
                BidProcessingStatus.BidderNotEligible);
        }

        await using var transaction =
            await db.Database.BeginTransactionAsync(
                IsolationLevel.ReadCommitted,
                cancellationToken);

        // Serialize bids for this auction across engine instances.
        var auctions = await db.Auctions
            .FromSqlInterpolated(
                $"SELECT * FROM auctions WHERE id = {auctionId} FOR UPDATE")
            .ToListAsync(cancellationToken);

        var auction = auctions.SingleOrDefault();

        if (auction is null)
        {
            return new BidProcessingResult(
                BidProcessingStatus.AuctionNotFound);
        }

        var item = await db.AuctionItems.AsNoTracking()
            .SingleAsync(
                x => x.Id == auction.ItemId,
                cancellationToken);

        var details = new AuctionDetails(auction, item);

        // Check retries before validating against the current price.
        var existingBid = await db.Bids.AsNoTracking()
            .SingleOrDefaultAsync(
                x => x.AuctionId == auctionId
                    && x.BidderId == bidderId
                    && x.RequestId == requestId,
                cancellationToken);

        if (existingBid is not null)
        {
            await transaction.CommitAsync(cancellationToken);

            if (existingBid.AmountCents != amountCents)
            {
                return new BidProcessingResult(
                    BidProcessingStatus.RequestConflict,
                    Auction: details);
            }

            return new BidProcessingResult(
                BidProcessingStatus.Accepted,
                BidDecision.Accepted,
                details,
                new BidDetails(existingBid, bidder.DisplayName),
                Replayed: true);
        }

        // Read the database clock after acquiring the auction lock.
        var now = await db.Database
            .SqlQueryRaw<DateTimeOffset>(
                "SELECT clock_timestamp() AS \"Value\"")
            .SingleAsync(cancellationToken);

        var stateChanged =
            auction.TryOpen(now) || auction.TryClose(now);

        var decision = auction.TryAcceptBid(
            bidderId,
            amountCents,
            now);

        if (decision != BidDecision.Accepted)
        {
            if (stateChanged)
            {
                await db.SaveChangesAsync(cancellationToken);
            }

            await transaction.CommitAsync(cancellationToken);

            return new BidProcessingResult(
                BidProcessingStatus.Rejected,
                decision,
                details,
                StateChanged: stateChanged);
        }

        var bid = new Bid(
            auctionId,
            bidderId,
            requestId,
            amountCents,
            auction.Version,
            now);

        db.Bids.Add(bid);

        // Persist the accepted bid and auction update atomically.
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return new BidProcessingResult(
            BidProcessingStatus.Accepted,
            decision,
            details,
            new BidDetails(bid, bidder.DisplayName),
            StateChanged: true);
    }
}