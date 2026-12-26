using Grpc.Core;

using RelayLot.Contracts.V1;
using RelayLot.Simulator.Configuration;
using RelayLot.Simulator.Services;
using RelayLot.Simulator.Strategies;

namespace RelayLot.Simulator;

public sealed class Worker(
    SimulatorSettings settings,
    SimulatorApi api,
    IHostApplicationLifetime lifetime,
    ILogger<Worker> logger) : BackgroundService
{
    private long _accepted;
    private long _rejected;
    private long _rpcFailures;

    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
    {
        if (!settings.Enabled)
        {
            logger.LogInformation("Simulator is disabled.");
            lifetime.StopApplication();
            return;
        }

        var profiles = BidderProfileFactory.Create(settings.BidderCount);

        logger.LogInformation(
            "Starting simulation with {BidderCount} bidders",
            profiles.Count);

        using var summaryCancellation =
            CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);

        var summaryTask = LogSummaryAsync(summaryCancellation.Token);

        try
        {
            var tasks = profiles
                .Select((profile, index) =>
                    RunBidderAsync(profile, index, stoppingToken))
                .ToArray();

            await Task.WhenAll(tasks);
        }
        catch (OperationCanceledException)
            when (stoppingToken.IsCancellationRequested)
        {
            // Normal shutdown.
        }
        finally
        {
            summaryCancellation.Cancel();
            await summaryTask;

            logger.LogInformation(
                "Simulation stopped. Accepted: {Accepted}, " +
                "Rejected: {Rejected}, RPC failures: {Failures}",
                Interlocked.Read(ref _accepted),
                Interlocked.Read(ref _rejected),
                Interlocked.Read(ref _rpcFailures));

            lifetime.StopApplication();
        }
    }

    private async Task RunBidderAsync(
        BidderProfile profile,
        int index,
        CancellationToken cancellationToken)
    {
        var random = settings.RandomSeed is int seed
            ? new Random(unchecked(seed + index))
            : new Random();

        // Spread login requests out instead of hitting the server at once.
        await Task.Delay(
            TimeSpan.FromMilliseconds(index * 500),
            cancellationToken);

        string? accessToken = null;
        var bidderId = string.Empty;
        var expiresAt = DateTimeOffset.MinValue;

        PlaceBidRequest? pending = null;
        var consecutiveFailures = 0;

        while (!cancellationToken.IsCancellationRequested)
        {
            var authenticating = false;

            try
            {
                var now = DateTimeOffset.UtcNow;

                if (string.IsNullOrWhiteSpace(accessToken) ||
                    expiresAt <= now.AddMinutes(1))
                {
                    authenticating = true;

                    var login = await api.LoginAsync(
                        profile.Email,
                        settings.Password,
                        cancellationToken);

                    if (login.User is null ||
                        login.User.Role != AccountRole.Bidder ||
                        string.IsNullOrWhiteSpace(login.User.UserId) ||
                        string.IsNullOrWhiteSpace(login.AccessToken) ||
                        login.ExpiresAt is null)
                    {
                        logger.LogError(
                            "Invalid login response for {Bidder}",
                            profile.Email);

                        return;
                    }

                    if (bidderId.Length > 0 &&
                        bidderId != login.User.UserId)
                    {
                        logger.LogError(
                            "Identity changed for {Bidder}",
                            profile.Email);

                        return;
                    }

                    bidderId = login.User.UserId;
                    accessToken = login.AccessToken;
                    expiresAt = login.ExpiresAt.ToDateTimeOffset();
                    authenticating = false;

                    logger.LogInformation(
                        "{Bidder} authenticated with {Behavior} strategy",
                        profile.Email,
                        profile.Behavior);
                }

                // Resolve an uncertain bid before placing another one.
                if (pending is null)
                {
                    pending = await FindBidAsync(
                        profile,
                        bidderId,
                        random,
                        cancellationToken);
                }

                if (pending is not null)
                {
                    var response = await api.PlaceBidAsync(
                        pending,
                        accessToken,
                        cancellationToken);

                    if (response.Outcome == BidOutcome.Accepted)
                    {
                        Interlocked.Increment(ref _accepted);

                        logger.LogInformation(
                            "{Bidder} bid accepted. Auction: {AuctionId}, " +
                            "Amount: {AmountCents} cents, Replayed: {Replayed}",
                            profile.Email,
                            pending.AuctionId,
                            pending.AmountCents,
                            response.Replayed);
                    }
                    else
                    {
                        Interlocked.Increment(ref _rejected);

                        logger.LogInformation(
                            "{Bidder} bid rejected. Auction: {AuctionId}, " +
                            "Outcome: {Outcome}",
                            profile.Email,
                            pending.AuctionId,
                            response.Outcome);
                    }

                    pending = null;
                }

                consecutiveFailures = 0;

                await Task.Delay(
                    TimeSpan.FromSeconds(
                        random.Next(
                            profile.MinDelaySeconds,
                            profile.MaxDelaySeconds + 1)),
                    cancellationToken);
            }
            catch (OperationCanceledException)
                when (cancellationToken.IsCancellationRequested)
            {
                break;
            }
            catch (RpcException)
                when (cancellationToken.IsCancellationRequested)
            {
                break;
            }
            catch (RpcException ex)
            {
                Interlocked.Increment(ref _rpcFailures);

                if (ex.StatusCode == StatusCode.Unauthenticated)
                {
                    if (authenticating)
                    {
                        logger.LogError(
                            "Login failed for {Bidder}. Check demo credentials.",
                            profile.Email);

                        return;
                    }

                    accessToken = null;
                }
                else if (ex.StatusCode is
                    StatusCode.PermissionDenied or
                    StatusCode.InvalidArgument or
                    StatusCode.NotFound or
                    StatusCode.FailedPrecondition or
                    StatusCode.Unimplemented or
                    StatusCode.AlreadyExists)
                {
                    logger.LogError(
                        "Stopping {Bidder} after RPC error {StatusCode}",
                        profile.Email,
                        ex.StatusCode);

                    return;
                }

                consecutiveFailures++;

                var delaySeconds =
                    ex.StatusCode == StatusCode.ResourceExhausted
                        ? 60 + random.Next(1, 11)
                        : Math.Min(
                            30,
                            1 << Math.Min(consecutiveFailures, 5))
                            + random.Next(1, 4);

                logger.LogWarning(
                    "{Bidder} RPC failed with {StatusCode}. " +
                    "Retrying in {DelaySeconds}s. Pending bid: {Pending}",
                    profile.Email,
                    ex.StatusCode,
                    delaySeconds,
                    pending is not null);

                // Keep the request ID if the previous bid may have committed.
                await Task.Delay(
                    TimeSpan.FromSeconds(delaySeconds),
                    cancellationToken);
            }
        }
    }

    private async Task<PlaceBidRequest?> FindBidAsync(
        BidderProfile profile,
        string bidderId,
        Random random,
        CancellationToken cancellationToken)
    {
        var response = await api.ListOpenAuctionsAsync(
            cancellationToken);

        var now = DateTimeOffset.UtcNow;

        var roll = random.NextDouble();

        var candidates = new List<(string AuctionId, long Amount)>();

        foreach (var auction in response.Auctions)
        {
            var amount = BidStrategy.Propose(
                auction,
                bidderId,
                profile,
                now,
                roll);

            if (amount is long proposedAmount)
            {
                candidates.Add((auction.AuctionId, proposedAmount));
            }
        }

        if (candidates.Count == 0)
        {
            return null;
        }

        var selected = candidates[random.Next(candidates.Count)];

        return new PlaceBidRequest
        {
            AuctionId = selected.AuctionId,
            AmountCents = selected.Amount,
            RequestId = Guid.NewGuid().ToString()
        };
    }

    private async Task LogSummaryAsync(
        CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(
            TimeSpan.FromSeconds(30));

        try
        {
            while (await timer.WaitForNextTickAsync(cancellationToken))
            {
                logger.LogInformation(
                    "Simulation summary | Accepted: {Accepted} | " +
                    "Rejected: {Rejected} | RPC failures: {Failures}",
                    Interlocked.Read(ref _accepted),
                    Interlocked.Read(ref _rejected),
                    Interlocked.Read(ref _rpcFailures));
            }
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            // The simulation is shutting down.
        }
    }
}