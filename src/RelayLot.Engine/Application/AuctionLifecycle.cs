using System.Data;
using Microsoft.EntityFrameworkCore;
using RelayLot.Domain.Enums;
using RelayLot.Engine.Infrastructure.Persistence;

namespace RelayLot.Engine.Application;

public sealed record AuctionLifecycleChange(
    Guid AuctionId,
    AuctionStatus Status,
    long Version);

public sealed class AuctionLifecycle(AuctionDbContext db)
{
    private const int BatchSize = 100;

    public async Task<IReadOnlyList<AuctionLifecycleChange>> ProcessDueAsync(
        CancellationToken cancellationToken)
    {
        await using var transaction =
            await db.Database.BeginTransactionAsync(
                IsolationLevel.ReadCommitted,
                cancellationToken);

        // Skip auctions that are currently being processed elsewhere.
        var auctions = await db.Auctions
            .FromSqlInterpolated($"""
                SELECT * FROM auctions
                WHERE
                    (status = {(int)AuctionStatus.Scheduled}
                        AND starts_at <= statement_timestamp())
                    OR
                    (status = {(int)AuctionStatus.Open}
                        AND ends_at <= statement_timestamp())
                ORDER BY ends_at, id
                LIMIT {BatchSize}
                FOR UPDATE SKIP LOCKED
                """)
            .ToListAsync(cancellationToken);

        var now = await db.Database
            .SqlQueryRaw<DateTimeOffset>(
                "SELECT clock_timestamp() AS \"Value\"")
            .SingleAsync(cancellationToken);

        var changes = new List<AuctionLifecycleChange>();

        foreach (var auction in auctions)
        {
            // An auction may have already expired during downtime.
            var changed =
                auction.TryClose(now) || auction.TryOpen(now);

            if (changed)
            {
                changes.Add(new AuctionLifecycleChange(
                    auction.Id,
                    auction.Status,
                    auction.Version));
            }
        }

        if (changes.Count > 0)
        {
            await db.SaveChangesAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);

        return changes;
    }
}