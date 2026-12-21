using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using RelayLot.Domain.Entities;
using RelayLot.Domain.Enums;

namespace RelayLot.Engine.Infrastructure.Persistence;

public static class DemoDataSeeder
{
    public static async Task SeedAsync(
        AuctionDbContext db,
        string password,
        CancellationToken cancellationToken = default)
    {
        var now = DateTimeOffset.UtcNow;

        await using var transaction =
            await db.Database.BeginTransactionAsync(cancellationToken);

        // Prevent two engine instances from running the seed concurrently.
        await db.Database.ExecuteSqlRawAsync(
            "SELECT pg_advisory_xact_lock(7241501)",
            cancellationToken);

        await SeedUsersAsync(db, password, now, cancellationToken);
        await SeedAuctionsAsync(db, now, cancellationToken);

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private static async Task SeedUsersAsync(
        AuctionDbContext db,
        string password,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var accounts =
            new List<(string Email, string Name, UserRole Role)>
            {
                ("admin@relaylot.test", "Administrator",
                    UserRole.Administrator),

                ("alice@relaylot.test", "Alice Morgan",
                    UserRole.Bidder),

                ("bob@relaylot.test", "Bob Chen",
                    UserRole.Bidder)
            };

        for (var i = 1; i <= 10; i++)
        {
            accounts.Add((
                $"bidder{i:D2}@relaylot.test",
                $"Simulated Bidder {i:D2}",
                UserRole.Bidder));
        }

        var hasher = new PasswordHasher<string>();

        foreach (var account in accounts)
        {
            var exists = await db.Users.AnyAsync(
                x => x.Email == account.Email,
                cancellationToken);

            if (exists)
            {
                continue;
            }

            var passwordHash =
                hasher.HashPassword(account.Email, password);

            db.Users.Add(new User(
                account.Email,
                account.Name,
                passwordHash,
                account.Role,
                now));
        }
    }

    private static async Task SeedAuctionsAsync(
        AuctionDbContext db,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var lots = new[]
        {
            new
            {
                Title = "Digital Oscilloscope",
                Description = "Refurbished four-channel bench oscilloscope.",
                Category = "Electronics",
                Condition = "Refurbished",
                StartingPrice = 50000L,
                Increment = 2500L,
                StartsAt = now.AddMinutes(-10),
                EndsAt = now.AddDays(30)
            },
            new
            {
                Title = "Industrial Centrifuge",
                Description = "High-speed laboratory centrifuge.",
                Category = "Laboratory Equipment",
                Condition = "Used - Good",
                StartingPrice = 120000L,
                Increment = 5000L,
                StartsAt = now.AddMinutes(-5),
                EndsAt = now.AddDays(7)
            },
            new
            {
                Title = "Precision Digital Multimeter",
                Description = "Calibrated bench multimeter for testing.",
                Category = "Test Equipment",
                Condition = "Like New",
                StartingPrice = 25000L,
                Increment = 1000L,
                StartsAt = now.AddHours(1),
                EndsAt = now.AddDays(3)
            }
        };

        foreach (var lot in lots)
        {
            // Leave existing lots untouched when the seed is rerun.
            var exists = await db.AuctionItems.AnyAsync(
                x => x.Title == lot.Title,
                cancellationToken);

            if (exists)
            {
                continue;
            }

            var item = new AuctionItem(
                lot.Title,
                lot.Description,
                lot.Category,
                lot.Condition);

            var auction = new Auction(
                item.Id,
                lot.StartingPrice,
                lot.Increment,
                lot.StartsAt,
                lot.EndsAt);

            auction.TryOpen(now);

            db.AuctionItems.Add(item);
            db.Auctions.Add(auction);
        }
    }
}