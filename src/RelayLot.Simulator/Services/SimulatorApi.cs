using Grpc.Core;
using RelayLot.Contracts.V1;

namespace RelayLot.Simulator.Services;

public sealed class SimulatorApi(
    AuthService.AuthServiceClient authClient,
    AuctionService.AuctionServiceClient auctionClient)
{
    public Task<LoginResponse> LoginAsync(
        string email,
        string password,
        CancellationToken cancellationToken)
    {
        return authClient.LoginAsync(
            new LoginRequest
            {
                Email = email,
                Password = password
            },
            deadline: DateTime.UtcNow.AddSeconds(10),
            cancellationToken: cancellationToken
        ).ResponseAsync;
    }

    public Task<ListAuctionsResponse> ListOpenAuctionsAsync(
        CancellationToken cancellationToken)
    {
        return auctionClient.ListAuctionsAsync(
            new ListAuctionsRequest
            {
                Status = AuctionState.Open,
                PageSize = 50,
                Offset = 0
            },
            deadline: DateTime.UtcNow.AddSeconds(10),
            cancellationToken: cancellationToken
        ).ResponseAsync;
    }

    public Task<PlaceBidResponse> PlaceBidAsync(
        PlaceBidRequest request,
        string accessToken,
        CancellationToken cancellationToken)
    {
        var headers = new Metadata
        {
            { "authorization", $"Bearer {accessToken}" }
        };

        return auctionClient.PlaceBidAsync(
            request,
            headers: headers,
            deadline: DateTime.UtcNow.AddSeconds(10),
            cancellationToken: cancellationToken
        ).ResponseAsync;
    }
}