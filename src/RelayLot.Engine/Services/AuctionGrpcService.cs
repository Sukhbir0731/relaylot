using Grpc.Core;

using RelayLot.Contracts.V1;
using RelayLot.Domain.Enums;
using RelayLot.Engine.Application;

using Microsoft.AspNetCore.Authorization;

using Google.Protobuf.WellKnownTypes;
using RelayLot.Engine.Infrastructure.Messaging;

namespace RelayLot.Engine.Services;

public sealed class AuctionGrpcService(
    AuctionQueries queries,
    BidProcessor bidProcessor,
    AuctionAdministration administration,
    RedisAuctionUpdateBus updateBus)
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

    [Authorize(Policy = "AdministratorOnly")]
    public override async Task<AuctionSnapshot> CreateAuction(
        CreateAuctionRequest request,
        ServerCallContext context)
    {
        RequireHttps(context);

        var startsAt = ParseTimestamp(
            request.StartsAt, "starts_at");

        var endsAt = ParseTimestamp(
            request.EndsAt, "ends_at");

        var command = new CreateAuctionCommand(
            request.Title,
            request.Description,
            request.Category,
            request.Condition,
            request.StartingPriceCents,
            request.MinimumIncrementCents,
            startsAt,
            endsAt);

        try
        {
            var details = await administration.CreateAsync(
     command,
     context.CancellationToken);

            await updateBus.PublishAsync(
                details.Auction.Id,
                details.Auction.Version);

            return AuctionGrpcMapper.ToSnapshot(details);
        }
        catch (ArgumentException exception)
        {
            throw new RpcException(new Status(
                StatusCode.InvalidArgument,
                exception.Message));
        }
    }

    [Authorize(Policy = "BidderOnly")]
    public override async Task<PlaceBidResponse> PlaceBid(
        PlaceBidRequest request,
        ServerCallContext context)
    {
        RequireHttps(context);

        var httpContext = context.GetHttpContext();

        var auctionId = ParseAuctionId(request.AuctionId);

        if (!Guid.TryParse(request.RequestId, out var requestId) ||
            requestId == Guid.Empty)
        {
            throw new RpcException(new Status(
                StatusCode.InvalidArgument,
                "Invalid bid request ID."));
        }

        // The bidder's identity comes from the validated token.
        var subject = httpContext.User.FindFirst("sub")?.Value;

        if (!Guid.TryParse(subject, out var bidderId) ||
            bidderId == Guid.Empty)
        {
            throw new RpcException(new Status(
                StatusCode.Unauthenticated,
                "Invalid user identity."));
        }

        var result = await bidProcessor.PlaceBidAsync(
            auctionId,
            bidderId,
            requestId,
            request.AmountCents,
            context.CancellationToken);

        if (result.StateChanged && result.Auction is not null)
        {
            await updateBus.PublishAsync(
                result.Auction.Auction.Id,
                result.Auction.Auction.Version);
        }

        if (result.Status == BidProcessingStatus.AuctionNotFound)
        {
            throw new RpcException(new Status(
                StatusCode.NotFound,
                "Auction not found."));
        }

        if (result.Status == BidProcessingStatus.BidderNotEligible ||
            result.Decision == BidDecision.InvalidBidder)
        {
            throw new RpcException(new Status(
                StatusCode.PermissionDenied,
                "User is not eligible to place bids."));
        }

        var (outcome, message) = result.Status switch
        {
            BidProcessingStatus.Accepted => (
                BidOutcome.Accepted,
                result.Replayed
                    ? "Bid was already accepted."
                    : "Bid accepted."),

            BidProcessingStatus.RequestConflict => (
                BidOutcome.RequestConflict,
                "Request ID was already used with a different amount."),

            BidProcessingStatus.Rejected => result.Decision switch
            {
                BidDecision.AuctionNotOpen => (
                    BidOutcome.AuctionNotOpen,
                    "Auction is not open."),

                BidDecision.AuctionEnded => (
                    BidOutcome.AuctionEnded,
                    "Auction has ended."),

                BidDecision.InvalidAmount => (
                    BidOutcome.InvalidAmount,
                    "Invalid bid amount."),

                BidDecision.BelowMinimumBid => (
                    BidOutcome.BelowMinimumBid,
                    "Bid is below the minimum required amount."),

                _ => throw new RpcException(new Status(
                    StatusCode.Internal,
                    "Unexpected bid decision."))
            },

            _ => throw new RpcException(new Status(
                StatusCode.Internal,
                "Unexpected bid processing result."))
        };

        var response = new PlaceBidResponse
        {
            Outcome = outcome,
            Message = message,
            Replayed = result.Replayed
        };

        if (result.Auction is not null)
        {
            response.Auction =
                AuctionGrpcMapper.ToSnapshot(result.Auction);
        }

        if (result.AcceptedBid is not null)
        {
            response.AcceptedBid =
                AuctionGrpcMapper.ToBidRecord(result.AcceptedBid);
        }

        return response;
    }

    [Authorize(Policy = "AdministratorOnly")]
    public override async Task<AuctionSnapshot> CancelAuction(
    CancelAuctionRequest request,
    ServerCallContext context)
    {
        RequireHttps(context);

        var auctionId = ParseAuctionId(request.AuctionId);

        var result = await administration.CancelAsync(
            auctionId,
            context.CancellationToken);

        if (result.Status == AuctionCancellationStatus.Cancelled &&
    result.Auction is not null)
        {
            await updateBus.PublishAsync(
                result.Auction.Auction.Id,
                result.Auction.Auction.Version);
        }

        return result.Status switch
        {
            AuctionCancellationStatus.Cancelled
                when result.Auction is not null =>
                    AuctionGrpcMapper.ToSnapshot(result.Auction),

            AuctionCancellationStatus.NotFound =>
                throw new RpcException(new Status(
                    StatusCode.NotFound,
                    "Auction not found.")),

            AuctionCancellationStatus.NotEligible =>
                throw new RpcException(new Status(
                    StatusCode.FailedPrecondition,
                    "Only auctions that have not started can be cancelled.")),

            _ => throw new RpcException(new Status(
                StatusCode.Internal,
                "Unexpected cancellation result."))
        };
    }
    private static void RequireHttps(ServerCallContext context)
    {
        if (!context.GetHttpContext().Request.IsHttps)
        {
            throw new RpcException(new Status(
                StatusCode.FailedPrecondition,
                "HTTPS is required for auction write operations."));
        }
    }

    private static DateTimeOffset ParseTimestamp(
        Timestamp? value,
        string fieldName)
    {
        if (value is null)
        {
            throw new RpcException(new Status(
                StatusCode.InvalidArgument,
                $"{fieldName} is required."));
        }

        try
        {
            return value.ToDateTimeOffset();
        }
        catch (InvalidOperationException)
        {
            throw new RpcException(new Status(
                StatusCode.InvalidArgument,
                $"Invalid timestamp: {fieldName}."));
        }
        catch (ArgumentException)
        {
            throw new RpcException(new Status(
                StatusCode.InvalidArgument,
                $"Invalid timestamp: {fieldName}."));
        }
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