using CampusMarket.Api.Infrastructure.Persistence;
using CampusMarket.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

namespace CampusMarket.IntegrationTests.Persistence;

// Runs the migrations by hand on a database of its own (never the one of a test host), so data can be
// inserted between the migration before AddModelVersions and AddModelVersions itself.
public sealed class AddModelVersionsMigrationTests : IAsyncLifetime
{
    private const string PreviousMigration = "20261130112935_AddAuditLog";
    private const string AddModelVersions = "20261130175212_AddModelVersions";
    private const string UniqueViolation = "23505";

    private static readonly DateTimeOffset T0 = new(2026, 10, 1, 9, 0, 0, TimeSpan.Zero);
    private static readonly string Sha = new('a', 64);
    private static readonly byte[] ArtifactBytes = [1, 2, 3];

    private readonly string _database = $"campusmarket_migration_{Guid.NewGuid():N}";
    private readonly Guid _listing = Guid.NewGuid();
    private string ConnectionString => SharedPostgres.ConnectionStringFor(_database);

    public Task InitializeAsync() => Task.CompletedTask;

    public Task DisposeAsync()
    {
        SharedPostgres.DropDatabase(_database);
        return Task.CompletedTask;
    }

    [Fact]
    public async Task Given_MigrationToAddModelVersions_When_ReadingModelVersions_Then_TableHasTheColumns()
    {
        // Act
        await MigrateAsync(AddModelVersions);

        // Assert
        var columns = await ColumnsAsync("ModelVersions");
        columns.Should().BeEquivalentTo(new Dictionary<string, (string Type, int? Length, string Nullable)>
        {
            ["Id"] = ("uuid", null, "NO"),
            ["Model"] = ("character varying", 32, "NO"),
            ["Version"] = ("integer", null, "NO"),
            ["Status"] = ("character varying", 16, "NO"),
            ["IsActive"] = ("boolean", null, "NO"),
            ["RunId"] = ("uuid", null, "YES"),
            ["CreatedAt"] = ("timestamp with time zone", null, "NO"),
            ["CreatedBy"] = ("uuid", null, "YES"),
            ["Algorithm"] = ("character varying", 100, "NO"),
            ["Settings"] = ("jsonb", null, "NO"),
            ["Metrics"] = ("jsonb", null, "YES"),
            ["GateReasons"] = ("character varying", 4000, "YES"),
            ["TrainRowCount"] = ("integer", null, "YES"),
            ["FeedbackRowCount"] = ("integer", null, "YES"),
            ["DatasetSha256"] = ("character varying", 64, "YES"),
            ["ModelSha256"] = ("character varying", 64, "NO"),
            ["ActivatedAt"] = ("timestamp with time zone", null, "YES"),
            ["ActivatedBy"] = ("uuid", null, "YES"),
        });
        (await ScalarAsync<long>("""SELECT COUNT(*) FROM "ModelVersions" """)).Should().Be(0);
    }

    [Fact]
    public async Task Given_MigrationToAddModelVersions_When_ReadingRetrainingRunsAndArtifacts_Then_TablesHaveTheColumns()
    {
        // Act
        await MigrateAsync(AddModelVersions);

        // Assert
        (await ColumnsAsync("RetrainingRuns")).Should().BeEquivalentTo(new Dictionary<string, (string Type, int? Length, string Nullable)>
        {
            ["Id"] = ("uuid", null, "NO"),
            ["RequestedBy"] = ("uuid", null, "NO"),
            ["RequestedAt"] = ("timestamp with time zone", null, "NO"),
            ["StartedAt"] = ("timestamp with time zone", null, "YES"),
            ["FinishedAt"] = ("timestamp with time zone", null, "YES"),
            ["Status"] = ("character varying", 16, "NO"),
            ["Stage"] = ("character varying", 32, "YES"),
            ["Progress"] = ("integer", null, "NO"),
            ["Error"] = ("character varying", 2000, "YES"),
            ["ExampleCounts"] = ("jsonb", null, "YES"),
        });
        (await ColumnsAsync("ModelArtifacts")).Should().BeEquivalentTo(new Dictionary<string, (string Type, int? Length, string Nullable)>
        {
            ["VersionId"] = ("uuid", null, "NO"),
            ["Content"] = ("bytea", null, "NO"),
        });
        (await ColumnsAsync("TrainingExamples"))["Price"].Should().Be(("numeric", (int?)null, "YES"));
    }

    [Fact]
    public async Task Given_MigrationToAddModelVersions_When_ReadingTheIndexes_Then_TheyExistWithTheirFilters()
    {
        // Act
        await MigrateAsync(AddModelVersions);

        // Assert
        var versions = await IndexesAsync("ModelVersions");
        versions.Keys.Should().BeEquivalentTo("PK_ModelVersions", "IX_ModelVersions_Model_Active", "IX_ModelVersions_Model_Version");
        versions["IX_ModelVersions_Model_Active"].Should().StartWith("CREATE UNIQUE INDEX")
            .And.Contain("(\"Model\")").And.Contain("WHERE \"IsActive\"");
        versions["IX_ModelVersions_Model_Version"].Should().StartWith("CREATE UNIQUE INDEX")
            .And.Contain("(\"Model\", \"Version\")");

        var runs = await IndexesAsync("RetrainingRuns");
        runs.Keys.Should().BeEquivalentTo("PK_RetrainingRuns", "IX_RetrainingRuns_RequestedAt", "IX_RetrainingRuns_OneOpen");
        runs["IX_RetrainingRuns_RequestedAt"].Should().Contain("(\"RequestedAt\" DESC)");
        runs["IX_RetrainingRuns_OneOpen"].Should().StartWith("CREATE UNIQUE INDEX")
            .And.Contain("'Queued'").And.Contain("'Running'");
    }

    [Fact]
    public async Task Given_ExamplesSavedBeforeTheMigration_When_MigratingToAddModelVersions_Then_PriceIsCopiedFromTheirListing()
    {
        // Arrange
        await MigrateAsync(PreviousMigration);
        await InsertListingAsync(price: 75m);
        var withListing = await InsertExampleAsync(_listing, "Spam");
        var withoutListing = await InsertExampleAsync(Guid.NewGuid(), "Spam");

        // Act
        await MigrateAsync(AddModelVersions);

        // Assert
        (await ScalarAsync<decimal>("""SELECT "Price" FROM "TrainingExamples" WHERE "Id" = @id""", ("id", withListing)))
            .Should().Be(75m);
        (await ScalarAsync<object>("""SELECT "Price" FROM "TrainingExamples" WHERE "Id" = @id""", ("id", withoutListing)))
            .Should().Be(DBNull.Value);
        (await ScalarAsync<long>("""SELECT COUNT(*) FROM "TrainingExamples" """)).Should().Be(2);
    }

    [Fact]
    public async Task Given_ActiveCategoryVersion_When_InsertingASecondActiveCategoryVersion_Then_UniqueViolation()
    {
        // Arrange
        await MigrateAsync(AddModelVersions);
        await InsertVersionAsync("Category", 0, isActive: true);

        // Act
        var act = () => InsertVersionAsync("Category", 1, isActive: true);

        // Assert
        (await act.Should().ThrowAsync<PostgresException>()).Which.SqlState.Should().Be(UniqueViolation);
        (await ScalarAsync<long>("""SELECT COUNT(*) FROM "ModelVersions" """)).Should().Be(1);
    }

    [Fact]
    public async Task Given_ActiveCategoryVersion_When_InsertingInactiveCategoryAndActiveSpamVersions_Then_TheyAreAccepted()
    {
        // Arrange
        await MigrateAsync(AddModelVersions);
        await InsertVersionAsync("Category", 0, isActive: true);

        // Act
        await InsertVersionAsync("Category", 1, isActive: false);
        await InsertVersionAsync("Category", 2, isActive: false);
        await InsertVersionAsync("Spam", 0, isActive: true);

        // Assert
        (await ScalarAsync<long>("""SELECT COUNT(*) FROM "ModelVersions" """)).Should().Be(4);
        (await ScalarAsync<long>("""SELECT COUNT(*) FROM "ModelVersions" WHERE "IsActive" """)).Should().Be(2);
    }

    [Fact]
    public async Task Given_CategoryV1_When_InsertingAnotherCategoryV1_Then_UniqueViolation()
    {
        // Arrange
        await MigrateAsync(AddModelVersions);
        await InsertVersionAsync("Category", 1, isActive: false);
        await InsertVersionAsync("Spam", 1, isActive: false);

        // Act
        var act = () => InsertVersionAsync("Category", 1, isActive: false);

        // Assert
        (await act.Should().ThrowAsync<PostgresException>()).Which.SqlState.Should().Be(UniqueViolation);
        (await ScalarAsync<long>("""SELECT COUNT(*) FROM "ModelVersions" """)).Should().Be(2);
    }

    [Theory]
    [InlineData("Queued", "Queued")]
    [InlineData("Queued", "Running")]
    [InlineData("Running", "Queued")]
    [InlineData("Running", "Running")]
    public async Task Given_OpenRun_When_InsertingASecondOpenRun_Then_UniqueViolation(string open, string second)
    {
        // Arrange
        await MigrateAsync(AddModelVersions);
        await InsertRunAsync(open);

        // Act
        var act = () => InsertRunAsync(second);

        // Assert
        (await act.Should().ThrowAsync<PostgresException>()).Which.SqlState.Should().Be(UniqueViolation);
        (await ScalarAsync<long>("""SELECT COUNT(*) FROM "RetrainingRuns" """)).Should().Be(1);
    }

    [Theory]
    [InlineData("Succeeded")]
    [InlineData("Failed")]
    [InlineData("Interrupted")]
    public async Task Given_OpenRun_When_InsertingFinishedRuns_Then_TheyAreAccepted(string finished)
    {
        // Arrange
        await MigrateAsync(AddModelVersions);
        await InsertRunAsync("Queued");

        // Act
        await InsertRunAsync(finished);
        await InsertRunAsync(finished);

        // Assert
        (await ScalarAsync<long>("""SELECT COUNT(*) FROM "RetrainingRuns" """)).Should().Be(3);
    }

    [Fact]
    public async Task Given_VersionWithArtifact_When_DeletingTheVersion_Then_TheArtifactIsDeleted()
    {
        // Arrange
        await MigrateAsync(AddModelVersions);
        var version = await InsertVersionAsync("Category", 1, isActive: false, status: "Accepted");
        await ExecuteAsync(
            """INSERT INTO "ModelArtifacts" ("VersionId", "Content") VALUES (@id, @content)""",
            ("id", version), ("content", ArtifactBytes));

        // Act
        await ExecuteAsync("""DELETE FROM "ModelVersions" WHERE "Id" = @id""", ("id", version));

        // Assert
        (await ScalarAsync<long>("""SELECT COUNT(*) FROM "ModelArtifacts" """)).Should().Be(0);
    }

    [Fact]
    public async Task Given_ArtifactForAnUnknownVersion_When_Inserting_Then_ForeignKeyViolation()
    {
        // Arrange
        await MigrateAsync(AddModelVersions);

        // Act
        var act = () => ExecuteAsync(
            """INSERT INTO "ModelArtifacts" ("VersionId", "Content") VALUES (@id, @content)""",
            ("id", Guid.NewGuid()), ("content", ArtifactBytes));

        // Assert
        (await act.Should().ThrowAsync<PostgresException>()).Which.SqlState.Should().Be("23503");
        (await ScalarAsync<long>("""SELECT COUNT(*) FROM "ModelArtifacts" """)).Should().Be(0);
    }

    [Fact]
    public async Task Given_VersionsRunsAndExamples_When_MigratingDownToPreviousMigration_Then_TablesAndPriceAreGoneAndExamplesRemain()
    {
        // Arrange
        await MigrateAsync(PreviousMigration);
        await InsertListingAsync(price: 75m);
        await InsertExampleAsync(_listing, "Spam");
        await MigrateAsync(AddModelVersions);
        await InsertVersionAsync("Category", 0, isActive: true);
        await InsertRunAsync("Queued");

        // Act
        await MigrateAsync(PreviousMigration);

        // Assert
        (await ScalarAsync<long>(
            "SELECT COUNT(*) FROM information_schema.tables WHERE table_name IN ('ModelVersions', 'RetrainingRuns', 'ModelArtifacts')"))
            .Should().Be(0);
        (await ColumnsAsync("TrainingExamples")).Should().NotContainKey("Price");
        (await ScalarAsync<long>("""SELECT COUNT(*) FROM "TrainingExamples" """)).Should().Be(1);
        (await ScalarAsync<long>("""SELECT COUNT(*) FROM "Listings" """)).Should().Be(1);
    }

    private async Task MigrateAsync(string targetMigration)
    {
        var options = new DbContextOptionsBuilder<CampusMarketDbContext>().UseNpgsql(ConnectionString, npgsql => npgsql.UseVector()).Options;
        await using var db = new CampusMarketDbContext(options);
        await db.GetService<IMigrator>().MigrateAsync(targetMigration);
    }

    private async Task InsertListingAsync(decimal price) =>
        await ExecuteAsync(
            """
            INSERT INTO "Listings" ("Id", "SellerId", "Title", "Category", "Condition", "Price", "Status", "Version", "CreatedAt")
            VALUES (@id, @seller, 'Manual POO', 'Textbook', 'Good', @price, 'Active', 1, @createdAt)
            """,
            ("id", _listing), ("seller", Guid.NewGuid()), ("price", price), ("createdAt", T0));

    private async Task<Guid> InsertExampleAsync(Guid listingId, string kind)
    {
        var id = Guid.NewGuid();
        await ExecuteAsync(
            """
            INSERT INTO "TrainingExamples" ("Id", "ListingId", "Kind", "Title", "Label", "Source", "CreatedAt", "CreatedBy")
            VALUES (@id, @listing, @kind, 'Manual POO', 'spam', 'Report', @createdAt, @createdBy)
            """,
            ("id", id), ("listing", listingId), ("kind", kind), ("createdAt", T0), ("createdBy", Guid.NewGuid()));
        return id;
    }

    private async Task<Guid> InsertVersionAsync(string model, int version, bool isActive, string status = "BuiltIn")
    {
        var id = Guid.NewGuid();
        await ExecuteAsync(
            """
            INSERT INTO "ModelVersions" ("Id", "Model", "Version", "Status", "IsActive", "CreatedAt", "Algorithm", "Settings", "ModelSha256")
            VALUES (@id, @model, @version, @status, @isActive, @createdAt, 'built-in', '{}'::jsonb, @sha)
            """,
            ("id", id), ("model", model), ("version", version), ("status", status), ("isActive", isActive),
            ("createdAt", T0), ("sha", Sha));
        return id;
    }

    private async Task InsertRunAsync(string status) =>
        await ExecuteAsync(
            """
            INSERT INTO "RetrainingRuns" ("Id", "RequestedBy", "RequestedAt", "Status", "Progress")
            VALUES (@id, @requestedBy, @requestedAt, @status, 0)
            """,
            ("id", Guid.NewGuid()), ("requestedBy", Guid.NewGuid()), ("requestedAt", T0), ("status", status));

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

    // Index name -> its definition (pg_indexes.indexdef).
    private async Task<Dictionary<string, string>> IndexesAsync(string table)
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "SELECT indexname, indexdef FROM pg_indexes WHERE tablename = @t", connection);
        command.Parameters.AddWithValue("t", table);
        await using var reader = await command.ExecuteReaderAsync();
        var indexes = new Dictionary<string, string>();
        while (await reader.ReadAsync())
            indexes[reader.GetString(0)] = reader.GetString(1);
        return indexes;
    }

    // Column name -> (data type, character maximum length, is_nullable).
    private async Task<Dictionary<string, (string Type, int? Length, string Nullable)>> ColumnsAsync(string table)
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "SELECT column_name, data_type, character_maximum_length, is_nullable FROM information_schema.columns WHERE table_name = @t",
            connection);
        command.Parameters.AddWithValue("t", table);
        await using var reader = await command.ExecuteReaderAsync();
        var columns = new Dictionary<string, (string, int?, string)>();
        while (await reader.ReadAsync())
            columns[reader.GetString(0)] = (
                reader.GetString(1),
                reader.IsDBNull(2) ? null : reader.GetInt32(2),
                reader.GetString(3));
        return columns;
    }
}
