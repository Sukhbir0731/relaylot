using RelayLot.Domain.Enums;

namespace RelayLot.Domain.Entities;

public sealed class Auction
{
    public const long MaxAmountCents = 100_000_000_000L;

    public Guid Id { get; private set; }
    public Guid ItemId { get; private set; }

    public long StartingPriceCents { get; private set; }
    public long CurrentPriceCents { get; private set; }
    public long MinimumIncrementCents { get; private set; }

    public DateTimeOffset StartsAt { get; private set; }
    public DateTimeOffset EndsAt { get; private set; }

    public AuctionStatus Status { get; private set; }

    public Guid? HighestBidderId { get; private set; }
    public Guid? WinnerId { get; private set; }

    public long Version { get; private set; }

    private Auction() { }

    public Auction(
        Guid itemId,
        long startingPriceCents,
        long minimumIncrementCents,
        DateTimeOffset startsAt,
        DateTimeOffset endsAt)
    {
        if (itemId == Guid.Empty)
        {
            throw new ArgumentException(
                "An auction requires a valid item.", nameof(itemId));
        }

        if (startingPriceCents <= 0 ||
            startingPriceCents > MaxAmountCents)
        {
            throw new ArgumentOutOfRangeException(
                nameof(startingPriceCents));
        }

        if (minimumIncrementCents <= 0 ||
            minimumIncrementCents > MaxAmountCents)
        {
            throw new ArgumentOutOfRangeException(
                nameof(minimumIncrementCents));
        }

        if (endsAt <= startsAt)
        {
            throw new ArgumentException(
                "Auction end time must be after its start time.");
        }

        Id = Guid.NewGuid();
        ItemId = itemId;
        StartingPriceCents = startingPriceCents;
        CurrentPriceCents = startingPriceCents;
        MinimumIncrementCents = minimumIncrementCents;
        StartsAt = startsAt.ToUniversalTime();
        EndsAt = endsAt.ToUniversalTime();
        Status = AuctionStatus.Scheduled;
        Version = 0;
    }

    public long GetMinimumBidCents()
    {
        // The first bidder only needs to meet the starting price.
        return HighestBidderId is null
            ? StartingPriceCents
            : CurrentPriceCents + MinimumIncrementCents;
    }

    public bool TryOpen(DateTimeOffset now)
    {
        if (Status != AuctionStatus.Scheduled ||
            now < StartsAt ||
            now >= EndsAt)
        {
            return false;
        }

        Status = AuctionStatus.Open;
        Version++;

        return true;
    }

    public BidDecision TryAcceptBid(
        Guid bidderId,
        long amountCents,
        DateTimeOffset now)
    {
        // Don't rely on the background worker to enforce the deadline.
        if (now >= EndsAt)
        {
            return BidDecision.AuctionEnded;
        }

        if (Status != AuctionStatus.Open || now < StartsAt)
        {
            return BidDecision.AuctionNotOpen;
        }

        if (bidderId == Guid.Empty)
        {
            return BidDecision.InvalidBidder;
        }

        if (amountCents <= 0 || amountCents > MaxAmountCents)
        {
            return BidDecision.InvalidAmount;
        }

        if (amountCents < GetMinimumBidCents())
        {
            return BidDecision.BelowMinimumBid;
        }

        CurrentPriceCents = amountCents;
        HighestBidderId = bidderId;
        Version++;

        return BidDecision.Accepted;
    }

    public bool TryClose(DateTimeOffset now)
    {
        if (Status is not (AuctionStatus.Open or AuctionStatus.Scheduled)
            || now < EndsAt)
        {
            return false;
        }

        // A scheduled auction may expire while the engine is offline.
        Status = AuctionStatus.Closed;
        WinnerId = HighestBidderId;
        Version++;

        return true;
    }

    public bool TryCancel(DateTimeOffset now)
    {
        if (Status != AuctionStatus.Scheduled || now >= StartsAt)
        {
            return false;
        }

        Status = AuctionStatus.Cancelled;
        Version++;

        return true;
    }
}