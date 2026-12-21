using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RelayLot.Engine.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "auction_items",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    title = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    description = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    category = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    condition = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_auction_items", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "users",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    email = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: false),
                    display_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    password_hash = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    role = table.Column<int>(type: "integer", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_users", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "auctions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    item_id = table.Column<Guid>(type: "uuid", nullable: false),
                    starting_price_cents = table.Column<long>(type: "bigint", nullable: false),
                    current_price_cents = table.Column<long>(type: "bigint", nullable: false),
                    minimum_increment_cents = table.Column<long>(type: "bigint", nullable: false),
                    starts_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ends_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    status = table.Column<int>(type: "integer", nullable: false),
                    highest_bidder_id = table.Column<Guid>(type: "uuid", nullable: true),
                    winner_id = table.Column<Guid>(type: "uuid", nullable: true),
                    version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_auctions", x => x.id);
                    table.CheckConstraint("ck_auctions_current_price", "current_price_cents BETWEEN starting_price_cents AND 100000000000");
                    table.CheckConstraint("ck_auctions_dates", "ends_at > starts_at");
                    table.CheckConstraint("ck_auctions_increment", "minimum_increment_cents BETWEEN 1 AND 100000000000");
                    table.CheckConstraint("ck_auctions_starting_price", "starting_price_cents BETWEEN 1 AND 100000000000");
                    table.CheckConstraint("ck_auctions_status", "status IN (0, 1, 2, 3)");
                    table.CheckConstraint("ck_auctions_version", "version >= 0");
                    table.ForeignKey(
                        name: "FK_auctions_auction_items_item_id",
                        column: x => x.item_id,
                        principalTable: "auction_items",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_auctions_users_highest_bidder_id",
                        column: x => x.highest_bidder_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_auctions_users_winner_id",
                        column: x => x.winner_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "bids",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    auction_id = table.Column<Guid>(type: "uuid", nullable: false),
                    bidder_id = table.Column<Guid>(type: "uuid", nullable: false),
                    request_id = table.Column<Guid>(type: "uuid", nullable: false),
                    amount_cents = table.Column<long>(type: "bigint", nullable: false),
                    auction_version = table.Column<long>(type: "bigint", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_bids", x => x.id);
                    table.CheckConstraint("ck_bids_amount", "amount_cents BETWEEN 1 AND 100000000000");
                    table.CheckConstraint("ck_bids_auction_version", "auction_version > 0");
                    table.ForeignKey(
                        name: "FK_bids_auctions_auction_id",
                        column: x => x.auction_id,
                        principalTable: "auctions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_bids_users_bidder_id",
                        column: x => x.bidder_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_auctions_highest_bidder_id",
                table: "auctions",
                column: "highest_bidder_id");

            migrationBuilder.CreateIndex(
                name: "IX_auctions_item_id",
                table: "auctions",
                column: "item_id");

            migrationBuilder.CreateIndex(
                name: "IX_auctions_status_ends_at",
                table: "auctions",
                columns: new[] { "status", "ends_at" });

            migrationBuilder.CreateIndex(
                name: "IX_auctions_status_starts_at",
                table: "auctions",
                columns: new[] { "status", "starts_at" });

            migrationBuilder.CreateIndex(
                name: "IX_auctions_winner_id",
                table: "auctions",
                column: "winner_id");

            migrationBuilder.CreateIndex(
                name: "IX_bids_auction_id_auction_version",
                table: "bids",
                columns: new[] { "auction_id", "auction_version" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_bids_auction_id_bidder_id_request_id",
                table: "bids",
                columns: new[] { "auction_id", "bidder_id", "request_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_bids_bidder_id",
                table: "bids",
                column: "bidder_id");

            migrationBuilder.CreateIndex(
                name: "IX_users_email",
                table: "users",
                column: "email",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "bids");

            migrationBuilder.DropTable(
                name: "auctions");

            migrationBuilder.DropTable(
                name: "auction_items");

            migrationBuilder.DropTable(
                name: "users");
        }
    }
}
