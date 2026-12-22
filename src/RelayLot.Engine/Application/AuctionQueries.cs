using Microsoft.EntityFrameworkCore;
using RelayLot.Domain.Entities;
using RelayLot.Domain.Enums;
using RelayLot.Engine.Infrastructure.Persistence;

namespace RelayLot.Engine.Application;

public sealed record AuctionDetails(
    Auction Auction,
    AuctionItem Item);

public sealed record BidDetails(
    Bid Bid,
    string BidderDisplayName);

public sealed class AuctionQueries(AuctionDbContext db)
{
    public async Task<List<AuctionDetails>> ListAsync(
        AuctionStatus? status,
        int offset,
        int limit,
        CancellationToken cancellationToken)
    {
        var auctions = db.Auctions.AsNoTracking();

        if (status.HasValue)
        {
            auctions = auctions.Where(x => x.Status == status.Value);
        }

        var query =
            from auction in auctions
            join item in db.AuctionItems.AsNoTracking()
                on auction.ItemId equals item.Id
            orderby auction.EndsAt, auction.Id
            select new AuctionDetails(auction, item);

        return await query
            .Skip(offset)
            .Take(limit)
            .ToListAsync(cancellationToken);
    }

    public async Task<AuctionDetails?> GetAsync(
        Guid auctionId,
        CancellationToken cancellationToken)
    {
        var query =
            from auction in db.Auctions.AsNoTracking()
            join item in db.AuctionItems.AsNoTracking()
                on auction.ItemId equals item.Id
            where auction.Id == auctionId
            select new AuctionDetails(auction, item);

        return await query.SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<bool> ExistsAsync(
        Guid auctionId,
        CancellationToken cancellationToken)
    {
        return await db.Auctions.AnyAsync(
            x => x.Id == auctionId,
            cancellationToken);
    }

    public async Task<List<BidDetails>> GetBidHistoryAsync(
        Guid auctionId,
        int offset,
        int limit,
        CancellationToken cancellationToken)
    {
        // The auction version gives us a reliable ordering for accepted bids.
        var query =
            from bid in db.Bids.AsNoTracking()
            join bidder in db.Users.AsNoTracking()
                on bid.BidderId equals bidder.Id
            where bid.AuctionId == auctionId
            orderby bid.AuctionVersion descending
            select new BidDetails(bid, bidder.DisplayName);

        return await query
            .Skip(offset)
            .Take(limit)
            .ToListAsync(cancellationToken);
    }
}