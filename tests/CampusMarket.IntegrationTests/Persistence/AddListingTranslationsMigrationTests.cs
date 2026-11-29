using CampusMarket.Api.Infrastructure.Persistence;
using CampusMarket.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

namespace CampusMarket.IntegrationTests.Persistence;

// Runs the migrations by hand on a database of its own (never the one of a test host), so listings can exist
// before AddListingTranslations and the table can be checked after it.
public sealed class AddListingTranslationsMigrationTests : IAsyncLifetime
{
    private const string PreviousMigration = "20261128191254_AddTwoFactor";
    private const string AddPickupPoints = "20261129084926_AddPickupPoints";
    private const string AddListingTranslations = "20261129131809_AddListingTranslations";

    private static readonly DateTimeOffset T0 = new(2026, 10, 1, 9, 0, 0, TimeSpan.Zero);

    private readonly string _database = $"campusmarket_migration_{Guid.NewGuid():N}";
    private readonly Guid _seller = Guid.NewGuid();
    private readonly Guid _listing = Guid.NewGuid();
    private string ConnectionString => SharedPostgres.ConnectionStringFor(_database);

    public Task InitializeAsync() => Task.CompletedTask;

    public Task DisposeAsync()
    {
        SharedPostgres.DropDatabase(_database);
        return Task.CompletedTask;
    }

    [Fact]
    public async Task Given_ListingsBeforeTheMigration_When_MigratingToAddListingTranslations_Then_TableHasTheColumnsAndTheListingsRemain()
    {
        // Arrange
        await MigrateAsync(PreviousMigration);
        await InsertSellerAndListingAsync(_listing);

        // Act
        await MigrateAsync(AddListingTranslations);

        // Assert
        var columns = await ColumnsAsync("ListingTranslations");
        columns.Should().BeEquivalentTo(new Dictionary<string, (string, string)>
        {
            ["ListingId"] = ("uuid", "NO"),
            ["TargetLanguage"] = ("character varying", "NO"),
            ["Title"] = ("character varying", "NO"),
            ["Description"] = ("text", "YES"),
            ["SourceLanguage"] = ("character varying", "NO"),
            ["SourceHash"] = ("character varying", "NO"),
            ["CreatedAt"] = ("timestamp with time zone", "NO")
        });
        (await MaxLengthsAsync()).Should().Equal(new Dictionary<string, int>
        {
            ["TargetLanguage"] = 10, ["Title"] = 500, ["SourceLanguage"] = 10, ["SourceHash"] = 64
        });
        (await ScalarAsync<long>("""SELECT COUNT(*) FROM "Listings" """)).Should().Be(1);
        (await ScalarAsync<long>("""SELECT COUNT(*) FROM "ListingTranslations" """)).Should().Be(0);
    }

    [Fact]
    public async Task Given_MigratedDatabase_When_InsertingTheSameListingAndLanguageTwice_Then_TheSecondInsertFailsAndAnotherLanguageWorks()
    {
        // Arrange
        await MigrateAsync(AddListingTranslations);
        await InsertSellerAndListingAsync(_listing);
        await InsertTranslationAsync(_listing, "en");

        // Act
        var duplicate = () => InsertTranslationAsync(_listing, "en");
        await InsertTranslationAsync(_listing, "ro");

        // Assert
        (await duplicate.Should().ThrowAsync<PostgresException>()).Which.SqlState.Should().Be(PostgresErrorCodes.UniqueViolation);
        (await ScalarAsync<long>("""SELECT COUNT(*) FROM "ListingTranslations" """)).Should().Be(2);
        (await ScalarAsync<string>(
            """SELECT constraint_name FROM information_schema.table_constraints WHERE table_name = 'ListingTranslations' AND constraint_type = 'PRIMARY KEY'"""))
            .Should().Be("PK_ListingTranslations");
    }

    [Fact]
    public async Task Given_MigratedDatabase_When_InsertingATranslationForAnUnknownListing_Then_ForeignKeyFails()
    {
        await MigrateAsync(AddListingTranslations);

        var act = () => InsertTranslationAsync(Guid.NewGuid(), "en");

        (await act.Should().ThrowAsync<PostgresException>()).Which.SqlState.Should().Be(PostgresErrorCodes.ForeignKeyViolation);
    }

    [Fact]
    public async Task Given_TranslatedListing_When_DeletingTheListing_Then_ItsTranslationsAreDeleted()
    {
        // Arrange
        await MigrateAsync(AddListingTranslations);
        await InsertSellerAndListingAsync(_listing);
        await InsertTranslationAsync(_listing, "en");
        await InsertTranslationAsync(_listing, "ro");

        // Act
        await ExecuteAsync("""DELETE FROM "Listings" WHERE "Id" = @id""", ("id", _listing));

        // Assert
        (await ScalarAsync<long>("""SELECT COUNT(*) FROM "ListingTranslations" """)).Should().Be(0);
    }

    [Fact]
    public async Task Given_MigratedDatabase_When_MigratingDownToAddTwoFactor_Then_TableIsGoneAndListingsRemain()
    {
        // Arrange
        await MigrateAsync(AddListingTranslations);
        await InsertSellerAndListingAsync(_listing);
        await InsertTranslationAsync(_listing, "en");

        // Act
        await MigrateAsync(PreviousMigration);

        // Assert
        (await ColumnsAsync("ListingTranslations")).Should().BeEmpty();
        (await ScalarAsync<long>("""SELECT COUNT(*) FROM "Listings" """)).Should().Be(1);
    }

    [Fact]
    public async Task Given_MigratedDatabase_When_ReadingTheHistory_Then_AddListingTranslationsIsAppliedAfterAddTwoFactorAndAddPickupPoints()
    {
        await MigrateAsync(AddListingTranslations);

        var applied = await AppliedMigrationsAsync();

        applied.Should().Contain([PreviousMigration, AddPickupPoints, AddListingTranslations]);
        applied.IndexOf(AddListingTranslations).Should().BeGreaterThan(applied.IndexOf(PreviousMigration));
        applied.IndexOf(AddListingTranslations).Should().BeGreaterThan(applied.IndexOf(AddPickupPoints));
    }

    private async Task<List<string>> AppliedMigrationsAsync()
    {
        var options = new DbContextOptionsBuilder<CampusMarketDbContext>().UseNpgsql(ConnectionString, npgsql => npgsql.UseVector()).Options;
        await using var db = new CampusMarketDbContext(options);
        return (await db.Database.GetAppliedMigrationsAsync()).ToList();
    }

    private async Task MigrateAsync(string targetMigration)
    {
        var options = new DbContextOptionsBuilder<CampusMarketDbContext>().UseNpgsql(ConnectionString, npgsql => npgsql.UseVector()).Options;
        await using var db = new CampusMarketDbContext(options);
        await db.GetService<IMigrator>().MigrateAsync(targetMigration);
    }

    private async Task InsertSellerAndListingAsync(Guid listing)
    {
        await ExecuteAsync(
            """
            INSERT INTO "Members" ("Id", "Name", "Email", "CreatedAt")
            VALUES (@id, 'Ion Ionescu', 'ion@student.ro', @createdAt)
            """,
            ("id", _seller), ("createdAt", T0));
        await ExecuteAsync(
            """
            INSERT INTO "Listings" ("Id", "SellerId", "Title", "Category", "Condition", "Price", "Status", "Version", "CreatedAt")
            VALUES (@id, @seller, 'Manual POO', 'Textbook', 'Good', 50, 'Active', 2, @createdAt)
            """,
            ("id", listing), ("seller", _seller), ("createdAt", T0));
    }

    private async Task InsertTranslationAsync(Guid listing, string language) =>
        await ExecuteAsync(
            """
            INSERT INTO "ListingTranslations" ("ListingId", "TargetLanguage", "Title", "Description", "SourceLanguage", "SourceHash", "CreatedAt")
            VALUES (@listing, @language, 'Manual POO', NULL, 'ro', @hash, @createdAt)
            """,
            ("listing", listing), ("language", language), ("hash", new string('a', 64)), ("createdAt", T0));

    private async Task ExecuteAsync(string sql, params (string Name, object Value)[] parameters)
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        foreach (var (name, value) in parameters)
            command.Parameters.AddWithValue(name, value);
        await command.ExecuteNonQueryAsync();
    }

    private async Task<T> ScalarAsync<T>(string sql, params (string Name, object Value)[] parameters)
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        foreach (var (name, value) in parameters)
            command.Parameters.AddWithValue(name, value);
        return (T)(await command.ExecuteScalarAsync())!;
    }

    // Column name -> (data type, is_nullable).
    private async Task<Dictionary<string, (string Type, string Nullable)>> ColumnsAsync(string table)
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "SELECT column_name, data_type, is_nullable FROM information_schema.columns WHERE table_name = @t", connection);
        command.Parameters.AddWithValue("t", table);
        await using var reader = await command.ExecuteReaderAsync();
        var columns = new Dictionary<string, (string, string)>();
        while (await reader.ReadAsync())
            columns[reader.GetString(0)] = (reader.GetString(1), reader.GetString(2));
        return columns;
    }

    private async Task<Dictionary<string, int>> MaxLengthsAsync()
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            """
            SELECT column_name, character_maximum_length FROM information_schema.columns
            WHERE table_name = 'ListingTranslations' AND character_maximum_length IS NOT NULL
            """, connection);
        await using var reader = await command.ExecuteReaderAsync();
        var lengths = new Dictionary<string, int>();
        while (await reader.ReadAsync())
            lengths[reader.GetString(0)] = reader.GetInt32(1);
        return lengths;
    }
}
