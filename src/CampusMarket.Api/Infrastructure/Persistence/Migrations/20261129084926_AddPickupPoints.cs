using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CampusMarket.Api.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261129084926_AddPickupPoints : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>(
            name: "PickupPointId",
            table: "Listings",
            type: "uuid",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "PickupPoints",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                Kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                Latitude = table.Column<double>(type: "double precision", nullable: false),
                Longitude = table.Column<double>(type: "double precision", nullable: false),
                IsActive = table.Column<bool>(type: "boolean", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PickupPoints", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Listings_PickupPointId",
            table: "Listings",
            column: "PickupPointId");

        migrationBuilder.CreateIndex(
            name: "IX_PickupPoints_Name",
            table: "PickupPoints",
            column: "Name");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "PickupPoints");

        migrationBuilder.DropIndex(
            name: "IX_Listings_PickupPointId",
            table: "Listings");

        migrationBuilder.DropColumn(
            name: "PickupPointId",
            table: "Listings");
    }
}
