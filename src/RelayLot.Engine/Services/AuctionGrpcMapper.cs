using Google.Protobuf.WellKnownTypes;
using RelayLot.Contracts.V1;
using RelayLot.Domain.Enums;
using RelayLot.Engine.Application;

namespace RelayLot.Engine.Services;

internal static class AuctionGrpcMapper
{
    public static AuctionSnapshot ToSnapshot(AuctionDetails details)
    {
        var auction = details.Auction;
        var item = details.Item;

        var snapshot = new AuctionSnapshot
        {
            AuctionId = auction.Id.ToString(),
            ItemId = item.Id.ToString(),
            Title = item.Title,
            Description = item.Description,
            Category = item.Category,
            Condition = item.Condition,

            StartingPriceCents = auction.StartingPriceCents,
            CurrentPriceCents = auction.CurrentPriceCents,
            MinimumIncrementCents = auction.MinimumIncrementCents,
            MinimumNextBidCents = auction.GetMinimumBidCents(),

            Status = ToContractState(auction.Status),
            StartsAt = Timestamp.FromDateTimeOffset(auction.StartsAt),
            EndsAt = Timestamp.FromDateTimeOffset(auction.EndsAt),

            Version = auction.Version
        };

        if (auction.HighestBidderId.HasValue)
        {
            snapshot.HighestBidderId =
                auction.HighestBidderId.Value.ToString();
        }

        if (auction.WinnerId.HasValue)
        {
            snapshot.WinnerId =
                auction.WinnerId.Value.ToString();
        }

        return snapshot;
    }

    public static BidRecord ToBidRecord(BidDetails details)
    {
        var bid = details.Bid;

        return new BidRecord
        {
            BidId = bid.Id.ToString(),
            AuctionId = bid.AuctionId.ToString(),
            BidderId = bid.BidderId.ToString(),
            BidderDisplayName = details.BidderDisplayName,
            AmountCents = bid.AmountCents,
            AuctionVersion = bid.AuctionVersion,
            CreatedAt = Timestamp.FromDateTimeOffset(bid.CreatedAt)
        };
    }

    private static AuctionState ToContractState(AuctionStatus status)
    {
        return status switch
        {
            AuctionStatus.Scheduled => AuctionState.Scheduled,
            AuctionStatus.Open => AuctionState.Open,
            AuctionStatus.Closed => AuctionState.Closed,
            AuctionStatus.Cancelled => AuctionState.Cancelled,

            _ => throw new InvalidOperationException(
                $"Unsupported auction status: {status}")
        };
    }
}