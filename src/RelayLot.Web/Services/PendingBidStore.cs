namespace RelayLot.Web.Services;

public sealed record PendingBid(
    Guid AuctionId,
    Guid BidderId,
    long AmountCents,
    Guid RequestId);

public sealed class PendingBidStore
{
    private readonly Dictionary<
        (Guid AuctionId, Guid BidderId),
        PendingBid> _pending = [];

    public PendingBid? Find(
        Guid auctionId,
        Guid bidderId)
    {
        return _pending.GetValueOrDefault(
            (auctionId, bidderId));
    }

    public PendingBid Begin(
        Guid auctionId,
        Guid bidderId,
        long amountCents)
    {
        var key = (auctionId, bidderId);

        if (_pending.TryGetValue(key, out var existing))
        {
            if (existing.AmountCents != amountCents)
            {
                throw new InvalidOperationException(
                    "Resolve the previous bid before changing its amount.");
            }

            return existing;
        }

        var attempt = new PendingBid(
            auctionId,
            bidderId,
            amountCents,
            Guid.NewGuid());

        _pending.Add(key, attempt);

        return attempt;
    }

    public void Complete(PendingBid attempt)
    {
        var key = (attempt.AuctionId, attempt.BidderId);

        if (_pending.TryGetValue(key, out var existing) &&
            existing.RequestId == attempt.RequestId)
        {
            _pending.Remove(key);
        }
    }
}