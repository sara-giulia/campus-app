using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CampusMarket.Api.Infrastructure.Persistence.Migrations;

/// <summary>
/// A draft needs only a title: Category, Condition and Price become nullable on Listings. Listing.Publish
/// refuses a draft until all three are set, so every listing that is not a Draft still has them.
/// </summary>
public partial class _20261204151535_MakeDraftListingFieldsOptional : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterColumn<decimal>(
            name: "Price",
            table: "Listings",
            type: "numeric",
            nullable: true,
            oldClrType: typeof(decimal),
            oldType: "numeric");

        migrationBuilder.AlterColumn<string>(
            name: "Condition",
            table: "Listings",
            type: "text",
            nullable: true,
            oldClrType: typeof(string),
            oldType: "text");

        migrationBuilder.AlterColumn<string>(
            name: "Category",
            table: "Listings",
            type: "text",
            nullable: true,
            oldClrType: typeof(string),
            oldType: "text");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // The old columns cannot hold an incomplete draft (an empty category is not a Category value),
        // so going back removes the drafts that were saved without category, condition or price.
        migrationBuilder.Sql(
            "DELETE FROM \"Listings\" WHERE \"Category\" IS NULL OR \"Condition\" IS NULL OR \"Price\" IS NULL;");

        migrationBuilder.AlterColumn<decimal>(
            name: "Price",
            table: "Listings",
            type: "numeric",
            nullable: false,
            defaultValue: 0m,
            oldClrType: typeof(decimal),
            oldType: "numeric",
            oldNullable: true);

        migrationBuilder.AlterColumn<string>(
            name: "Condition",
            table: "Listings",
            type: "text",
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "text",
            oldNullable: true);

        migrationBuilder.AlterColumn<string>(
            name: "Category",
            table: "Listings",
            type: "text",
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "text",
            oldNullable: true);
    }
}
