namespace RelayLot.Domain.Entities;

public sealed class Bid
{
    public Guid Id { get; private set; }
    public Guid AuctionId { get; private set; }
    public Guid BidderId { get; private set; }
    public Guid RequestId { get; private set; }

    public long AmountCents { get; private set; }
    public long AuctionVersion { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    private Bid() { }

    public Bid(
        Guid auctionId,
        Guid bidderId,
        Guid requestId,
        long amountCents,
        long auctionVersion,
        DateTimeOffset createdAt)
    {
        if (auctionId == Guid.Empty)
        {
            throw new ArgumentException(
                "Invalid auction ID.", nameof(auctionId));
        }

        if (bidderId == Guid.Empty)
        {
            throw new ArgumentException(
                "Invalid bidder ID.", nameof(bidderId));
        }

        if (requestId == Guid.Empty)
        {
            throw new ArgumentException(
                "A request ID is required.", nameof(requestId));
        }

        if (amountCents <= 0 || amountCents > Auction.MaxAmountCents)
        {
            throw new ArgumentOutOfRangeException(nameof(amountCents));
        }

        if (auctionVersion <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(auctionVersion));
        }

        Id = Guid.NewGuid();
        AuctionId = auctionId;
        BidderId = bidderId;
        RequestId = requestId;
        AmountCents = amountCents;
        AuctionVersion = auctionVersion;
        CreatedAt = createdAt.ToUniversalTime();
    }
}