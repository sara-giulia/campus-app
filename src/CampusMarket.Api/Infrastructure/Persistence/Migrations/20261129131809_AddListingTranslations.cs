using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CampusMarket.Api.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261129131809_AddListingTranslations : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "ListingTranslations",
            columns: table => new
            {
                ListingId = table.Column<Guid>(type: "uuid", nullable: false),
                TargetLanguage = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                Title = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                Description = table.Column<string>(type: "text", nullable: true),
                SourceLanguage = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                SourceHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ListingTranslations", x => new { x.ListingId, x.TargetLanguage });
                table.ForeignKey(
                    name: "FK_ListingTranslations_Listings_ListingId",
                    column: x => x.ListingId,
                    principalTable: "Listings",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "ListingTranslations");
    }
}
