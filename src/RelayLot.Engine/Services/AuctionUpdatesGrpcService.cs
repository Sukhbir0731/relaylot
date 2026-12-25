using System.Diagnostics;
using Grpc.Core;
using RelayLot.Contracts.V1;
using RelayLot.Engine.Infrastructure.Messaging;
using StackExchange.Redis;

namespace RelayLot.Engine.Services;

public sealed class AuctionUpdatesGrpcService(
    RedisAuctionUpdateBus updateBus)
    : AuctionUpdatesService.AuctionUpdatesServiceBase
{
    private static readonly TimeSpan ResyncInterval =
        TimeSpan.FromSeconds(15);

    public override async Task Watch(
        WatchAuctionUpdatesRequest request,
        IServerStreamWriter<AuctionUpdate> responseStream,
        ServerCallContext context)
    {
        var cancellationToken = context.CancellationToken;

        AuctionUpdateSubscription subscription;

        try
        {
            subscription = await updateBus.SubscribeAsync();
        }
        catch (RedisException)
        {
            throw new RpcException(new Status(
                StatusCode.Unavailable,
                "Live auction updates are temporarily unavailable."));
        }

        await using var activeSubscription = subscription;

        try
        {
            // Always reload current state when a client connects.
            await responseStream.WriteAsync(new AuctionUpdate
            {
                ResyncRequired = true
            });

            var refreshClock = Stopwatch.StartNew();

            while (!cancellationToken.IsCancellationRequested)
            {
                var remaining =
                    ResyncInterval - refreshClock.Elapsed;

                if (remaining <= TimeSpan.Zero)
                {
                    // Recover from lost or dropped notifications.
                    await responseStream.WriteAsync(
                        new AuctionUpdate
                        {
                            ResyncRequired = true
                        });

                    refreshClock.Restart();
                    continue;
                }

                using var timeout =
                    CancellationTokenSource
                        .CreateLinkedTokenSource(
                            cancellationToken);

                timeout.CancelAfter(remaining);

                AuctionChangeNotice notice;

                try
                {
                    notice = await subscription.Reader
                        .ReadAsync(timeout.Token);
                }
                catch (OperationCanceledException)
                    when (!cancellationToken.IsCancellationRequested)
                {
                    continue;
                }

                await responseStream.WriteAsync(
                    new AuctionUpdate
                    {
                        AuctionId = notice.AuctionId.ToString(),
                        Version = notice.Version
                    });
            }
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            // Normal client disconnect.
        }
    }
}