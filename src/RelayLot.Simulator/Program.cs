using RelayLot.Contracts.V1;
using RelayLot.Simulator;
using RelayLot.Simulator.Configuration;
using RelayLot.Simulator.Services;

var builder = Host.CreateApplicationBuilder(args);

var settings = builder.Configuration
    .GetSection("Simulator")
    .Get<SimulatorSettings>() ?? new SimulatorSettings();

settings.Validate();

var engineAddress = builder.Configuration["Engine:Address"]
    ?? "https://localhost:7011";

if (!Uri.TryCreate(
        engineAddress,
        UriKind.Absolute,
        out var engineUri) ||
    engineUri.Scheme != Uri.UriSchemeHttps)
{
    throw new InvalidOperationException(
        "Configure a valid HTTPS engine address.");
}

builder.Services.AddSingleton(settings);

builder.Services
    .AddGrpcClient<AuthService.AuthServiceClient>(options =>
    {
        options.Address = engineUri;
    });

builder.Services
    .AddGrpcClient<AuctionService.AuctionServiceClient>(options =>
    {
        options.Address = engineUri;
    });

builder.Services.AddSingleton<SimulatorApi>();

builder.Services.AddHostedService<Worker>();

var host = builder.Build();

await host.RunAsync();