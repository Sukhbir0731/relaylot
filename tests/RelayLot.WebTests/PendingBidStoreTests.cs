using RelayLot.Web.Services;
using Xunit;

namespace RelayLot.WebTests;

public sealed class PendingBidStoreTests
{
    [Fact]
    public void RepeatedAttempt_ReusesRequestId()
    {
        var store = new PendingBidStore();

        var auctionId = Guid.NewGuid();
        var bidderId = Guid.NewGuid();

        var first = store.Begin(
            auctionId, bidderId, 50_000);

        var retry = store.Begin(
            auctionId, bidderId, 50_000);

        Assert.Equal(first.RequestId, retry.RequestId);
    }

    [Fact]
    public void PendingAttempt_CannotChangeAmount()
    {
        var store = new PendingBidStore();

        var auctionId = Guid.NewGuid();
        var bidderId = Guid.NewGuid();

        store.Begin(auctionId, bidderId, 50_000);

        Assert.Throws<InvalidOperationException>(() =>
            store.Begin(auctionId, bidderId, 55_000));
    }

    [Fact]
    public void DifferentBidders_HaveIndependentAttempts()
    {
        var store = new PendingBidStore();

        var auctionId = Guid.NewGuid();

        var first = store.Begin(
            auctionId,
            Guid.NewGuid(),
            50_000);

        var second = store.Begin(
            auctionId,
            Guid.NewGuid(),
            50_000);

        Assert.NotEqual(first.RequestId, second.RequestId);
    }

    [Fact]
    public void CompletedAttempt_AllowsNewRequest()
    {
        var store = new PendingBidStore();

        var auctionId = Guid.NewGuid();
        var bidderId = Guid.NewGuid();

        var first = store.Begin(
            auctionId, bidderId, 50_000);

        store.Complete(first);

        Assert.Null(store.Find(auctionId, bidderId));

        var second = store.Begin(
            auctionId, bidderId, 55_000);

        Assert.NotEqual(first.RequestId, second.RequestId);

        // A delayed response must not remove a newer attempt.
        store.Complete(first);

        Assert.Equal(
            second,
            store.Find(auctionId, bidderId));
    }
}