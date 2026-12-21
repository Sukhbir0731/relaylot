namespace RelayLot.Domain.Enums;

public enum BidDecision
{
    Accepted = 0,
    AuctionNotOpen = 1,
    AuctionEnded = 2,
    InvalidBidder = 3,
    InvalidAmount = 4,
    BelowMinimumBid = 5
}