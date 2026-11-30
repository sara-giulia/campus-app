using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CampusMarket.Api.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261130003631_AddListingCustomPickup : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "CustomPickupLabel",
            table: "Listings",
            type: "character varying(150)",
            maxLength: 150,
            nullable: true);

        migrationBuilder.AddColumn<double>(
            name: "CustomPickupLatitude",
            table: "Listings",
            type: "double precision",
            nullable: true);

        migrationBuilder.AddColumn<double>(
            name: "CustomPickupLongitude",
            table: "Listings",
            type: "double precision",
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "CustomPickupLabel",
            table: "Listings");

        migrationBuilder.DropColumn(
            name: "CustomPickupLatitude",
            table: "Listings");

        migrationBuilder.DropColumn(
            name: "CustomPickupLongitude",
            table: "Listings");
    }
}
