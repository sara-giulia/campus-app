using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CampusMarket.Api.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261210112425_AddWeeklyDigest : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "DigestPeriodStart",
            table: "Members",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<bool>(
            name: "WeeklyDigestEnabled",
            table: "Members",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<decimal>(
            name: "KnownPrice",
            table: "Favorites",
            type: "numeric",
            nullable: true);

        // The favorites saved before this migration start from the listing's price now, so the first
        // digest does not report a change that was never seen.
        migrationBuilder.Sql(
            "UPDATE \"Favorites\" AS f SET \"KnownPrice\" = l.\"Price\" FROM \"Listings\" AS l WHERE l.\"Id\" = f.\"ListingId\";");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "DigestPeriodStart",
            table: "Members");

        migrationBuilder.DropColumn(
            name: "WeeklyDigestEnabled",
            table: "Members");

        migrationBuilder.DropColumn(
            name: "KnownPrice",
            table: "Favorites");
    }
}
