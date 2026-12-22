using Grpc.Core;
using RelayLot.Contracts.V1;
using RelayLot.Domain.Enums;
using RelayLot.Engine.Application;

namespace RelayLot.Engine.Services;

public sealed class AuctionGrpcService(AuctionQueries queries)
    : AuctionService.AuctionServiceBase
{
    private const int DefaultPageSize = 20;
    private const int MaxPageSize = 100;

    public override async Task<ListAuctionsResponse> ListAuctions(
        ListAuctionsRequest request,
        ServerCallContext context)
    {
        var pageSize = ValidatePagination(
            request.PageSize, request.Offset);

        AuctionStatus? status = request.HasStatus
            ? ParseStatus(request.Status)
            : null;

        // Fetch one extra row so we can tell whether another page exists.
        var auctions = await queries.ListAsync(
            status,
            request.Offset,
            pageSize + 1,
            context.CancellationToken);

        var response = new ListAuctionsResponse
        {
            HasMore = auctions.Count > pageSize
        };

        response.Auctions.AddRange(
            auctions.Take(pageSize)
                .Select(AuctionGrpcMapper.ToSnapshot));

        return response;
    }

    public override async Task<AuctionSnapshot> GetAuction(
        GetAuctionRequest request,
        ServerCallContext context)
    {
        var auctionId = ParseAuctionId(request.AuctionId);

        var details = await queries.GetAsync(
            auctionId,
            context.CancellationToken);

        if (details is null)
        {
            throw new RpcException(
                new Status(StatusCode.NotFound, "Auction not found."));
        }

        return AuctionGrpcMapper.ToSnapshot(details);
    }

    public override async Task<GetBidHistoryResponse> GetBidHistory(
        GetBidHistoryRequest request,
        ServerCallContext context)
    {
        var auctionId = ParseAuctionId(request.AuctionId);

        var pageSize = ValidatePagination(
            request.PageSize, request.Offset);

        if (!await queries.ExistsAsync(
                auctionId, context.CancellationToken))
        {
            throw new RpcException(
                new Status(StatusCode.NotFound, "Auction not found."));
        }

        var bids = await queries.GetBidHistoryAsync(
            auctionId,
            request.Offset,
            pageSize + 1,
            context.CancellationToken);

        var response = new GetBidHistoryResponse
        {
            HasMore = bids.Count > pageSize
        };

        response.Bids.AddRange(
            bids.Take(pageSize)
                .Select(AuctionGrpcMapper.ToBidRecord));

        return response;
    }

    private static Guid ParseAuctionId(string value)
    {
        if (!Guid.TryParse(value, out var id) || id == Guid.Empty)
        {
            throw new RpcException(
                new Status(
                    StatusCode.InvalidArgument,
                    "Invalid auction ID."));
        }

        return id;
    }

    private static int ValidatePagination(int pageSize, int offset)
    {
        if (pageSize < 0 || pageSize > MaxPageSize || offset < 0)
        {
            throw new RpcException(
                new Status(
                    StatusCode.InvalidArgument,
                    "Invalid pagination parameters."));
        }

        return pageSize == 0 ? DefaultPageSize : pageSize;
    }

    private static AuctionStatus ParseStatus(AuctionState status)
    {
        return status switch
        {
            AuctionState.Scheduled => AuctionStatus.Scheduled,
            AuctionState.Open => AuctionStatus.Open,
            AuctionState.Closed => AuctionStatus.Closed,
            AuctionState.Cancelled => AuctionStatus.Cancelled,

            _ => throw new RpcException(
                new Status(
                    StatusCode.InvalidArgument,
                    "Invalid auction status."))
        };
    }
}