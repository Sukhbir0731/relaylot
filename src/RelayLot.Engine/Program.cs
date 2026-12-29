using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.EntityFrameworkCore;
using RelayLot.Engine.Infrastructure.Persistence;
using RelayLot.Engine.Application;
using RelayLot.Engine.Workers;
using RelayLot.Engine.Application.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using RelayLot.Domain.Enums;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using StackExchange.Redis;
using RelayLot.Engine.Infrastructure.Messaging;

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

builder.Services.AddScoped<AuctionQueries>();
builder.Services.AddScoped<BidProcessor>();
builder.Services.AddScoped<AuctionLifecycle>();
builder.Services.AddScoped<AuctionAdministration>();
builder.Services.AddHostedService<AuctionLifecycleWorker>();
builder.Services.AddScoped<CredentialAuthenticator>();

var jwtSettings = JwtSettings.Load(builder.Configuration);

builder.Services.AddSingleton(jwtSettings);
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<JwtTokenGenerator>();

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters =
            jwtSettings.CreateValidationParameters();
    });

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("BidderOnly", policy =>
        policy.RequireRole(nameof(UserRole.Bidder)));

    options.AddPolicy("AdministratorOnly", policy =>
        policy.RequireRole(nameof(UserRole.Administrator)));
});

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode =
        StatusCodes.Status429TooManyRequests;

    options.AddPolicy("LoginRateLimit", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey:
                httpContext.Connection.RemoteIpAddress?.ToString()
                ?? "unknown",

            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 30,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                AutoReplenishment = true
            }));
});

builder.Services.AddSingleton<IConnectionMultiplexer>(_ =>
{
    var connectionString =
        builder.Configuration.GetConnectionString("Redis")
        ?? throw new InvalidOperationException(
            "Redis connection string is missing.");

    var options = ConfigurationOptions.Parse(
        connectionString);

    options.AbortOnConnectFail = false;
    options.ConnectTimeout = 5000;
    options.ConnectRetry = 2;
    options.SyncTimeout = 5000;
    options.AsyncTimeout = 5000;

    return ConnectionMultiplexer.Connect(options);
});

builder.Services.AddSingleton<RedisAuctionUpdateBus>();

var app = builder.Build();

app.UseRouting();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

if (app.Configuration.GetValue<bool>("Database:MigrateOnly"))
{
    await using var scope = app.Services.CreateAsyncScope();

    var dbContext = scope.ServiceProvider
        .GetRequiredService<AuctionDbContext>();

    await dbContext.Database.MigrateAsync();

    app.Logger.LogInformation("Database migrations completed.");

    return;
}

if (app.Configuration.GetValue<bool>("DemoSeed:Enabled"))
{
    if (!app.Environment.IsDevelopment())
    {
        throw new InvalidOperationException(
            "Demo seeding is only available in development.");
    }

    var password = app.Configuration["DemoSeed:Password"];

    if (string.IsNullOrWhiteSpace(password) || password.Length < 12)
    {
        throw new InvalidOperationException(
            "Configure a demo password with at least 12 characters.");
    }

    await using var scope = app.Services.CreateAsyncScope();

    var db = scope.ServiceProvider
        .GetRequiredService<AuctionDbContext>();

    await DemoDataSeeder.SeedAsync(db, password);

    app.Logger.LogInformation("Demo data seeding completed.");

    return;
}

// Temporary template service.
app.MapGrpcService<GreeterService>();
app.MapGrpcService<AuctionGrpcService>();
app.MapGrpcService<AuctionUpdatesGrpcService>();
app.MapGrpcService<AuthGrpcService>()
    .RequireRateLimiting("LoginRateLimit");

app.MapGet("/", () => "RelayLot Auction Engine");

// Liveness: verifies that the application responds.
app.MapHealthChecks("/health/live", new HealthCheckOptions
{
    Predicate = _ => false
});

// Readiness: verifies infrastructure dependencies.
app.MapHealthChecks("/health/ready");

app.Run();