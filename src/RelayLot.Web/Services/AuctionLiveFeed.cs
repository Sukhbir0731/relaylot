using System.Diagnostics;
using Grpc.Core;

namespace RelayLot.Web.Services;

public sealed class AuctionLiveFeed(
    AuctionApi api,
    ILogger<AuctionLiveFeed> logger)
{
    private sealed class FeedState
    {
        public int Dirty = 1;
        public long LastSignal;
    }

    public async Task RunAsync(
        Func<bool, Task> refresh,
        CancellationToken cancellationToken)
    {
        using var lifetime =
            CancellationTokenSource.CreateLinkedTokenSource(
                cancellationToken);

        var state = new FeedState();

        var listener = ListenAsync(state, lifetime.Token);

        try
        {
            using var timer =
                new PeriodicTimer(TimeSpan.FromSeconds(1));

            var refreshClock = Stopwatch.StartNew();
            var previouslyLive = false;

            while (await timer.WaitForNextTickAsync(
                       lifetime.Token))
            {
                var lastSignal =
                    Volatile.Read(ref state.LastSignal);

                var isLive = lastSignal != 0 &&
                    Stopwatch.GetElapsedTime(lastSignal)
                        <= TimeSpan.FromSeconds(25);

                var dirty =
                    Interlocked.Exchange(ref state.Dirty, 0) == 1;

                var refreshInterval = isLive
                    ? TimeSpan.FromSeconds(15)
                    : TimeSpan.FromSeconds(5);

                if (dirty ||
                    isLive != previouslyLive ||
                    refreshClock.Elapsed >= refreshInterval)
                {
                    await refresh(isLive);

                    refreshClock.Restart();
                    previouslyLive = isLive;
                }
            }
        }
        catch (OperationCanceledException)
            when (lifetime.IsCancellationRequested)
        {
            // The page or circuit is shutting down.
        }
        finally
        {
            lifetime.Cancel();
            await listener;
        }
    }

    private async Task ListenAsync(
        FeedState state,
        CancellationToken cancellationToken)
    {
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                try
                {
                    using var stream = api.Watch(
                        cancellationToken);

                    await foreach (var update in stream
                        .ResponseStream
                        .ReadAllAsync(cancellationToken))
                    {
                        Volatile.Write(
                            ref state.LastSignal,
                            Stopwatch.GetTimestamp());

                        // Multiple updates can share one refresh.
                        Interlocked.Exchange(ref state.Dirty, 1);
                    }
                }
                catch (RpcException exception)
                    when (!cancellationToken.IsCancellationRequested)
                {
                    logger.LogDebug(
                        exception,
                        "Live updates disconnected. Retrying.");
                }
                finally
                {
                    Volatile.Write(ref state.LastSignal, 0);
                    Interlocked.Exchange(ref state.Dirty, 1);
                }

                await Task.Delay(
                    TimeSpan.FromSeconds(5),
                    cancellationToken);
            }
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (RpcException)
            when (cancellationToken.IsCancellationRequested)
        {
        }
    }
}