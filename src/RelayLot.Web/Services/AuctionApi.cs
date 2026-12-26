using Grpc.Core;
using RelayLot.Contracts.V1;

namespace RelayLot.Web.Services;

public sealed class AuctionApi(
    AuthService.AuthServiceClient auth,
    AuctionService.AuctionServiceClient auctions,
    AuctionUpdatesService.AuctionUpdatesServiceClient updates)
{
    public async Task<LoginResponse> LoginAsync(
        string email,
        string password,
        CancellationToken cancellationToken)
    {
        return await auth.LoginAsync(
            new LoginRequest
            {
                Email = email,
                Password = password
            },
            deadline: DateTime.UtcNow.AddSeconds(10),
            cancellationToken: cancellationToken);
    }

    public async Task<ListAuctionsResponse> ListAsync(
        AuctionState? status,
        int offset,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var request = new ListAuctionsRequest
        {
            Offset = offset,
            PageSize = pageSize
        };

        if (status.HasValue)
        {
            request.Status = status.Value;
        }

        return await auctions.ListAuctionsAsync(
            request,
            deadline: DateTime.UtcNow.AddSeconds(10),
            cancellationToken: cancellationToken);
    }

    public async Task<AuctionSnapshot> GetAsync(
        Guid auctionId,
        CancellationToken cancellationToken)
    {
        return await auctions.GetAuctionAsync(
            new GetAuctionRequest
            {
                AuctionId = auctionId.ToString()
            },
            deadline: DateTime.UtcNow.AddSeconds(10),
            cancellationToken: cancellationToken);
    }

    public async Task<GetBidHistoryResponse> GetHistoryAsync(
        Guid auctionId,
        int offset,
        int pageSize,
        CancellationToken cancellationToken)
    {
        return await auctions.GetBidHistoryAsync(
            new GetBidHistoryRequest
            {
                AuctionId = auctionId.ToString(),
                Offset = offset,
                PageSize = pageSize
            },
            deadline: DateTime.UtcNow.AddSeconds(10),
            cancellationToken: cancellationToken);
    }

    public AsyncServerStreamingCall<AuctionUpdate> Watch(
        CancellationToken cancellationToken)
    {
        return updates.Watch(
            new WatchAuctionUpdatesRequest(),
            cancellationToken: cancellationToken);
    }
}