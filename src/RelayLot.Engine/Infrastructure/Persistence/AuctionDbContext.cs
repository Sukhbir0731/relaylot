using Microsoft.EntityFrameworkCore;
using RelayLot.Domain.Entities;

namespace RelayLot.Engine.Infrastructure.Persistence;

public sealed class AuctionDbContext : DbContext
{
    public AuctionDbContext(
        DbContextOptions<AuctionDbContext> options)
        : base(options)
    {
    }

    public DbSet<User> Users => Set<User>();
    public DbSet<AuctionItem> AuctionItems => Set<AuctionItem>();
    public DbSet<Auction> Auctions => Set<Auction>();
    public DbSet<Bid> Bids => Set<Bid>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        ConfigureUsers(modelBuilder);
        ConfigureAuctionItems(modelBuilder);
        ConfigureAuctions(modelBuilder);
        ConfigureBids(modelBuilder);
    }

    private static void ConfigureUsers(ModelBuilder modelBuilder)
    {
        var entity = modelBuilder.Entity<User>();

        entity.ToTable("users");

        entity.HasKey(x => x.Id);

        entity.Property(x => x.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        entity.Property(x => x.Email)
            .HasColumnName("email")
            .HasMaxLength(254)
            .IsRequired();

        entity.Property(x => x.DisplayName)
            .HasColumnName("display_name")
            .HasMaxLength(100)
            .IsRequired();

        entity.Property(x => x.PasswordHash)
            .HasColumnName("password_hash")
            .HasMaxLength(500)
            .IsRequired();

        entity.Property(x => x.Role)
            .HasColumnName("role")
            .HasConversion<int>();

        entity.Property(x => x.CreatedAt)
            .HasColumnName("created_at");

        entity.HasIndex(x => x.Email)
            .IsUnique();
    }

    private static void ConfigureAuctionItems(ModelBuilder modelBuilder)
    {
        var entity = modelBuilder.Entity<AuctionItem>();

        entity.ToTable("auction_items");

        entity.HasKey(x => x.Id);

        entity.Property(x => x.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        entity.Property(x => x.Title)
            .HasColumnName("title")
            .HasMaxLength(150)
            .IsRequired();

        entity.Property(x => x.Description)
            .HasColumnName("description")
            .HasMaxLength(2000)
            .IsRequired();

        entity.Property(x => x.Category)
            .HasColumnName("category")
            .HasMaxLength(100)
            .IsRequired();

        entity.Property(x => x.Condition)
            .HasColumnName("condition")
            .HasMaxLength(80)
            .IsRequired();
    }

    private static void ConfigureAuctions(ModelBuilder modelBuilder)
    {
        var entity = modelBuilder.Entity<Auction>();

        entity.ToTable("auctions", table =>
        {
            table.HasCheckConstraint(
                "ck_auctions_dates",
                "ends_at > starts_at");

            table.HasCheckConstraint(
                "ck_auctions_starting_price",
                $"starting_price_cents BETWEEN 1 AND {Auction.MaxAmountCents}");

            table.HasCheckConstraint(
                "ck_auctions_current_price",
                $"current_price_cents BETWEEN starting_price_cents AND {Auction.MaxAmountCents}");

            table.HasCheckConstraint(
                "ck_auctions_increment",
                $"minimum_increment_cents BETWEEN 1 AND {Auction.MaxAmountCents}");

            table.HasCheckConstraint(
                "ck_auctions_status",
                "status IN (0, 1, 2, 3)");

            table.HasCheckConstraint(
                "ck_auctions_version",
                "version >= 0");
        });

        entity.HasKey(x => x.Id);

        entity.Property(x => x.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        entity.Property(x => x.ItemId)
            .HasColumnName("item_id");

        entity.Property(x => x.StartingPriceCents)
            .HasColumnName("starting_price_cents");

        entity.Property(x => x.CurrentPriceCents)
            .HasColumnName("current_price_cents");

        entity.Property(x => x.MinimumIncrementCents)
            .HasColumnName("minimum_increment_cents");

        entity.Property(x => x.StartsAt)
            .HasColumnName("starts_at");

        entity.Property(x => x.EndsAt)
            .HasColumnName("ends_at");

        entity.Property(x => x.Status)
            .HasColumnName("status")
            .HasConversion<int>();

        entity.Property(x => x.HighestBidderId)
            .HasColumnName("highest_bidder_id");

        entity.Property(x => x.WinnerId)
            .HasColumnName("winner_id");

        // Reject stale updates from another application instance.
        entity.Property(x => x.Version)
            .HasColumnName("version")
            .IsConcurrencyToken();

        entity.HasOne<AuctionItem>()
            .WithMany()
            .HasForeignKey(x => x.ItemId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.HighestBidderId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.WinnerId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasIndex(x => new { x.Status, x.StartsAt });
        entity.HasIndex(x => new { x.Status, x.EndsAt });
    }

    private static void ConfigureBids(ModelBuilder modelBuilder)
    {
        var entity = modelBuilder.Entity<Bid>();

        entity.ToTable("bids", table =>
        {
            table.HasCheckConstraint(
                "ck_bids_amount",
                $"amount_cents BETWEEN 1 AND {Auction.MaxAmountCents}");

            table.HasCheckConstraint(
                "ck_bids_auction_version",
                "auction_version > 0");
        });

        entity.HasKey(x => x.Id);

        entity.Property(x => x.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        entity.Property(x => x.AuctionId)
            .HasColumnName("auction_id");

        entity.Property(x => x.BidderId)
            .HasColumnName("bidder_id");

        entity.Property(x => x.RequestId)
            .HasColumnName("request_id");

        entity.Property(x => x.AmountCents)
            .HasColumnName("amount_cents");

        entity.Property(x => x.AuctionVersion)
            .HasColumnName("auction_version");

        entity.Property(x => x.CreatedAt)
            .HasColumnName("created_at");

        entity.HasOne<Auction>()
            .WithMany()
            .HasForeignKey(x => x.AuctionId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.BidderId)
            .OnDelete(DeleteBehavior.Restrict);

        // Protect accepted bids against duplicate client retries.
        entity.HasIndex(x => new
        {
            x.AuctionId,
            x.BidderId,
            x.RequestId
        }).IsUnique();

        entity.HasIndex(x => new
        {
            x.AuctionId,
            x.AuctionVersion
        }).IsUnique();
    }
}