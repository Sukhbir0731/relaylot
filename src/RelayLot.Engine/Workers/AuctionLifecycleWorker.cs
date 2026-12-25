using RelayLot.Engine.Application;
using RelayLot.Engine.Infrastructure.Messaging;
namespace RelayLot.Engine.Workers;

public sealed class AuctionLifecycleWorker(
    IServiceScopeFactory scopeFactory,
    ILogger<AuctionLifecycleWorker> logger,
    RedisAuctionUpdateBus updateBus)
    : BackgroundService
{
    private static readonly TimeSpan ProcessingInterval =
        TimeSpan.FromSeconds(2);

    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(ProcessingInterval);

        logger.LogInformation("Auction lifecycle worker started.");

        try
        {
            do
            {
                try
                {
                    await using var scope =
                        scopeFactory.CreateAsyncScope();

                    var lifecycle = scope.ServiceProvider
                        .GetRequiredService<AuctionLifecycle>();

                    var changes = await lifecycle.ProcessDueAsync(
                        stoppingToken);

                    foreach (var change in changes)
                    {
                        logger.LogInformation(
                            "Auction {AuctionId} transitioned to {Status}, version {Version}.",
                            change.AuctionId,
                            change.Status,
                            change.Version);
                        await updateBus.PublishAsync(
change.AuctionId,
change.Version);
                    }
                }
                catch (Exception ex)
                    when (!stoppingToken.IsCancellationRequested)
                {
                    // A temporary database outage shouldn't stop the worker.
                    logger.LogError(
                        ex,
                        "Auction lifecycle processing failed.");
                }
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException)
            when (stoppingToken.IsCancellationRequested)
        {
            // Normal application shutdown.
        }

        logger.LogInformation("Auction lifecycle worker stopped.");
    }
}