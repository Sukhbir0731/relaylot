using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.EntityFrameworkCore;
using RelayLot.Engine.Infrastructure.Persistence;

using Npgsql;

using RelayLot.Engine.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddGrpc();

// Build PostgreSQL connection settings.
var database = builder.Configuration.GetSection("Database");

var postgresConnectionString = new NpgsqlConnectionStringBuilder
{
    Host = database["Host"],
    Port = database.GetValue<int>("Port"),
    Database = database["Name"],
    Username = database["Username"],
    Password = database["Password"]
        ?? throw new InvalidOperationException(
            "Database password is not configured."),
    Timeout = 5,
    CommandTimeout = 5
}.ConnectionString;

var redisConnectionString =
    builder.Configuration.GetConnectionString("Redis")
    ?? throw new InvalidOperationException(
        "Redis connection is not configured.");

// Register infrastructure health checks.
builder.Services.AddHealthChecks()
    .AddNpgSql(
        postgresConnectionString,
        name: "postgres",
        failureStatus: HealthStatus.Unhealthy,
        timeout: TimeSpan.FromSeconds(5))
    .AddRedis(
        redisConnectionString,
        name: "redis",
        failureStatus: HealthStatus.Degraded,
        timeout: TimeSpan.FromSeconds(5));

builder.Services.AddDbContext<AuctionDbContext>(options =>
    options.UseNpgsql(postgresConnectionString));

var app = builder.Build();

// Temporary template service.
app.MapGrpcService<GreeterService>();

app.MapGet("/", () => "RelayLot Auction Engine");

// Liveness: verifies that the application responds.
app.MapHealthChecks("/health/live", new HealthCheckOptions
{
    Predicate = _ => false
});

// Readiness: verifies infrastructure dependencies.
app.MapHealthChecks("/health/ready");

app.Run();