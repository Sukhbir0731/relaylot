using Microsoft.Extensions.Logging.Abstractions;
using RelayLot.Engine.Infrastructure.Messaging;
using StackExchange.Redis;
using Testcontainers.Redis;

namespace RelayLot.IntegrationTests;

public sealed class RedisAuctionUpdateTests : IAsyncLifetime
{
    private readonly RedisContainer _redis =
        new RedisBuilder("redis:7.4-alpine").Build();

    public async Task InitializeAsync()
    {
        await _redis.StartAsync();
    }

    public Task DisposeAsync()
    {
        return _redis.DisposeAsync().AsTask();
    }

    [Fact]
    public async Task SeparateEngineConnections_ReceiveSameUpdate()
    {
        using var publisherConnection =
            await ConnectionMultiplexer.ConnectAsync(
                _redis.GetConnectionString());

        using var firstConnection =
            await ConnectionMultiplexer.ConnectAsync(
                _redis.GetConnectionString());

        using var secondConnection =
            await ConnectionMultiplexer.ConnectAsync(
                _redis.GetConnectionString());

        var publisher = CreateBus(publisherConnection);

        var firstEngine = CreateBus(firstConnection);
        var secondEngine = CreateBus(secondConnection);

        await using var firstSubscription =
            await firstEngine.SubscribeAsync();

        await using var secondSubscription =
            await secondEngine.SubscribeAsync();

        var auctionId = Guid.NewGuid();

        await publisher.PublishAsync(auctionId, 5);

        using var timeout =
            new CancellationTokenSource(
                TimeSpan.FromSeconds(10));

        var firstUpdate = await firstSubscription.Reader
            .ReadAsync(timeout.Token);

        var secondUpdate = await secondSubscription.Reader
            .ReadAsync(timeout.Token);

        Assert.Equal(auctionId, firstUpdate.AuctionId);
        Assert.Equal(5L, firstUpdate.Version);

        Assert.Equal(firstUpdate, secondUpdate);
    }

    [Fact]
    public async Task DisconnectingSubscriber_DoesNotAffectOthers()
    {
        using var connection =
            await ConnectionMultiplexer.ConnectAsync(
                _redis.GetConnectionString());

        var bus = CreateBus(connection);

        await using var remainingSubscriber =
            await bus.SubscribeAsync();

        await using (var temporarySubscriber =
            await bus.SubscribeAsync())
        {
            // Simulate a client disconnecting.
        }

        var auctionId = Guid.NewGuid();

        await bus.PublishAsync(auctionId, 2);

        using var timeout =
            new CancellationTokenSource(
                TimeSpan.FromSeconds(10));

        var update = await remainingSubscriber.Reader
            .ReadAsync(timeout.Token);

        Assert.Equal(auctionId, update.AuctionId);
        Assert.Equal(2L, update.Version);
    }

    private static RedisAuctionUpdateBus CreateBus(
        IConnectionMultiplexer connection)
    {
        return new RedisAuctionUpdateBus(
            connection,
            NullLogger<RedisAuctionUpdateBus>.Instance);
    }
}