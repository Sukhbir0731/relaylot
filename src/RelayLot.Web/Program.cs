using MudBlazor.Services;
using RelayLot.Web.Components;
using MudBlazor.Services;
using RelayLot.Contracts.V1;
using RelayLot.Web.Services;

var builder = WebApplication.CreateBuilder(args);

// Add MudBlazor services
builder.Services.AddMudServices();

// Add services to the container.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

builder.Services.AddMudServices();

var engineAddress = builder.Configuration["Engine:Address"];

if (!Uri.TryCreate(
        engineAddress,
        UriKind.Absolute,
        out var engineUri) ||
    engineUri.Scheme != Uri.UriSchemeHttps)
{
    throw new InvalidOperationException(
        "An HTTPS engine address must be configured.");
}

builder.Services.AddGrpcClient<AuthService.AuthServiceClient>(
    options => options.Address = engineUri);

builder.Services.AddGrpcClient<AuctionService.AuctionServiceClient>(
    options => options.Address = engineUri);

builder.Services.AddGrpcClient<
    AuctionUpdatesService.AuctionUpdatesServiceClient>(
    options => options.Address = engineUri);

builder.Services.AddScoped<UserSession>();
builder.Services.AddScoped<PendingBidStore>();
builder.Services.AddScoped<AuctionApi>();
builder.Services.AddScoped<AuctionLiveFeed>();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);

app.UseHttpsRedirection();


app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
