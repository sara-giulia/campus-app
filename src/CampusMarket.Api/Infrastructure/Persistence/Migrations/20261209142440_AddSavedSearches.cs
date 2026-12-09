using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CampusMarket.Api.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261209142440_AddSavedSearches : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "SavedSearches",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                MemberId = table.Column<Guid>(type: "uuid", nullable: false),
                Keyword = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                Category = table.Column<string>(type: "text", nullable: true),
                Condition = table.Column<string>(type: "text", nullable: true),
                MinPrice = table.Column<decimal>(type: "numeric", nullable: true),
                MaxPrice = table.Column<decimal>(type: "numeric", nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_SavedSearches", x => x.Id);
                table.ForeignKey(
                    name: "FK_SavedSearches_Members_MemberId",
                    column: x => x.MemberId,
                    principalTable: "Members",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "SavedSearchMatches",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                SavedSearchId = table.Column<Guid>(type: "uuid", nullable: false),
                ListingId = table.Column<Guid>(type: "uuid", nullable: false),
                MatchedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_SavedSearchMatches", x => x.Id);
                table.ForeignKey(
                    name: "FK_SavedSearchMatches_Listings_ListingId",
                    column: x => x.ListingId,
                    principalTable: "Listings",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_SavedSearchMatches_SavedSearches_SavedSearchId",
                    column: x => x.SavedSearchId,
                    principalTable: "SavedSearches",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_SavedSearches_MemberId",
            table: "SavedSearches",
            column: "MemberId");

        migrationBuilder.CreateIndex(
            name: "IX_SavedSearchMatches_ListingId",
            table: "SavedSearchMatches",
            column: "ListingId");

        migrationBuilder.CreateIndex(
            name: "IX_SavedSearchMatches_SavedSearchId_ListingId",
            table: "SavedSearchMatches",
            columns: new[] { "SavedSearchId", "ListingId" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "SavedSearchMatches");

        migrationBuilder.DropTable(
            name: "SavedSearches");
    }
}
