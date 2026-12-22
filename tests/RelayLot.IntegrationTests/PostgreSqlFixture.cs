using Microsoft.EntityFrameworkCore;
using RelayLot.Engine.Infrastructure.Persistence;
using Testcontainers.PostgreSql;
using Xunit;

namespace RelayLot.IntegrationTests;

public sealed class PostgreSqlFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres =
        new PostgreSqlBuilder("postgres:17-alpine")
            .WithDatabase("relaylot_tests")
            .WithUsername("relaylot_test")
            .WithPassword(Guid.NewGuid().ToString("N"))
            .Build();

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();

        await using var db = CreateDbContext();

        await db.Database.MigrateAsync();
    }

    public AuctionDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<AuctionDbContext>()
            .UseNpgsql(_postgres.GetConnectionString())
            .Options;

        return new AuctionDbContext(options);
    }

    public Task DisposeAsync()
    {
        return _postgres.DisposeAsync().AsTask();
    }
}