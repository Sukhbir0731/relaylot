using System.Text.Json;
using System.Threading.Channels;

using StackExchange.Redis;

namespace RelayLot.Engine.Infrastructure.Messaging;

public sealed record AuctionChangeNotice(
    Guid AuctionId,
    long Version);

public sealed class AuctionUpdateSubscription(
    ChannelReader<AuctionChangeNotice> reader,
    Func<Task> close) : IAsyncDisposable
{
    private int _disposed;

    public ChannelReader<AuctionChangeNotice> Reader { get; }
        = reader;

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 0)
        {
            await close();
        }
    }
}

public sealed class RedisAuctionUpdateBus(
    IConnectionMultiplexer connection,
    ILogger<RedisAuctionUpdateBus> logger)
{
    private static readonly RedisChannel UpdatesChannel =
        RedisChannel.Literal("relaylot:auctions:updates:v1");

    public async Task PublishAsync(
        Guid auctionId,
        long version)
    {
        var notice = new AuctionChangeNotice(
            auctionId,
            version);

        var payload = JsonSerializer.Serialize(notice);

        try
        {
            await connection.GetSubscriber()
                .PublishAsync(UpdatesChannel, payload);
        }
        catch (RedisException exception)
        {
            // The database transaction has already committed.
            // Notification failures must not invalidate the write.
            logger.LogWarning(
                exception,
                "Could not publish auction update for {AuctionId}, version {Version}.",
                auctionId,
                version);
        }
    }

    public async Task<AuctionUpdateSubscription> SubscribeAsync()
    {
        var subscriber = connection.GetSubscriber();

        var queue = Channel.CreateBounded<AuctionChangeNotice>(
            new BoundedChannelOptions(128)
            {
                SingleReader = true,
                SingleWriter = false,
                FullMode = BoundedChannelFullMode.DropOldest
            });

        Action<RedisChannel, RedisValue> handler = (_, value) =>
        {
            try
            {
                var notice =
                    JsonSerializer.Deserialize<AuctionChangeNotice>(
                        value.ToString());

                if (notice is not null &&
                    notice.AuctionId != Guid.Empty &&
                    notice.Version >= 0)
                {
                    queue.Writer.TryWrite(notice);
                }
            }
            catch (JsonException)
            {
                // Ignore malformed notifications.
            }
        };

        async Task CloseAsync()
        {
            queue.Writer.TryComplete();

            try
            {
                await subscriber.UnsubscribeAsync(
                    UpdatesChannel,
                    handler);
            }
            catch (RedisException exception)
            {
                logger.LogWarning(
                    exception,
                    "Could not remove auction update subscription.");
            }
        }

        try
        {
            await subscriber.SubscribeAsync(
                UpdatesChannel,
                handler);
        }
        catch (Exception exception)
        {
            logger.LogWarning(
                exception,
                "Failed to establish Redis auction update subscription.");

            await CloseAsync();
            throw;
        }

        return new AuctionUpdateSubscription(
            queue.Reader,
            CloseAsync);
    }
}