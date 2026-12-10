using CampusMarket.Api.Infrastructure.Persistence;
using CampusMarket.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using Pgvector.EntityFrameworkCore;

namespace CampusMarket.IntegrationTests.Persistence;

// Runs the migrations by hand on a database of its own (never the one of a test host), so a member can be
// inserted between the migration before AddAccountLockout and AddAccountLockout itself.
public sealed class AddAccountLockoutMigrationTests : IAsyncLifetime
{
    private const string PreviousMigration = "20261209142440_AddSavedSearches";
    private const string AddAccountLockout = "20261210130423_AddAccountLockout";
    private const string TimestampWithTimeZone = "timestamp with time zone";

    private static readonly DateTimeOffset T0 = new(2026, 10, 1, 9, 0, 0, TimeSpan.Zero);

    private readonly string _database = $"campusmarket_migration_{Guid.NewGuid():N}";
    private readonly Guid _ana = Guid.NewGuid();
    private string ConnectionString => SharedPostgres.ConnectionStringFor(_database);

    public Task InitializeAsync() => Task.CompletedTask;

    public Task DisposeAsync()
    {
        SharedPostgres.DropDatabase(_database);
        return Task.CompletedTask;
    }

    [Fact]
    public async Task Given_MemberBeforeTheMigration_When_MigratingToAddAccountLockout_Then_TheColumnsExistWithZeroAndNull()
    {
        // Arrange
        await MigrateAsync(PreviousMigration);
        await InsertMemberAsync(_ana, "ana@student.ro");

        // Act
        await MigrateAsync(AddAccountLockout);

        // Assert
        var columns = await ColumnsAsync("Members");
        columns["FailedLoginCount"].Should().Be(("integer", "NO"));
        columns["FirstFailedLoginAt"].Should().Be((TimestampWithTimeZone, "YES"));
        columns["LockedUntil"].Should().Be((TimestampWithTimeZone, "YES"));
        (await ScalarAsync<string>(
            """SELECT column_default FROM information_schema.columns WHERE table_name = 'Members' AND column_name = 'FailedLoginCount'"""))
            .Should().Be("0");

        (await ScalarAsync<long>("""SELECT COUNT(*) FROM "Members" """)).Should().Be(1);
        (await ScalarAsync<long>(
            """
            SELECT COUNT(*) FROM "Members"
            WHERE "Id" = @id AND "FailedLoginCount" = 0 AND "FirstFailedLoginAt" IS NULL AND "LockedUntil" IS NULL
            """, ("id", _ana))).Should().Be(1);
    }

    [Fact]
    public async Task Given_MigratedDatabase_When_InsertingAMemberWithoutTheLockoutColumns_Then_TheyAreZeroAndNull()
    {
        // Arrange
        await MigrateAsync(AddAccountLockout);
        var id = Guid.NewGuid();

        // Act
        await InsertMemberAsync(id, "ion@student.ro");

        // Assert
        (await ScalarAsync<int>("""SELECT "FailedLoginCount" FROM "Members" WHERE "Id" = @id""", ("id", id))).Should().Be(0);
        (await ScalarAsync<long>(
            """SELECT COUNT(*) FROM "Members" WHERE "Id" = @id AND "FirstFailedLoginAt" IS NULL AND "LockedUntil" IS NULL""",
            ("id", id))).Should().Be(1);
    }

    [Fact]
    public async Task Given_MigratedDatabase_When_StoringALock_Then_TheTimestampsAreKept()
    {
        // Arrange
        await MigrateAsync(AddAccountLockout);
        await InsertMemberAsync(_ana, "ana@student.ro");
        var lockedUntil = T0.AddMinutes(15);

        // Act
        await ExecuteAsync(
            """UPDATE "Members" SET "FailedLoginCount" = 3, "FirstFailedLoginAt" = @first, "LockedUntil" = @until WHERE "Id" = @id""",
            ("first", T0), ("until", lockedUntil), ("id", _ana));

        // Assert
        (await ScalarAsync<int>("""SELECT "FailedLoginCount" FROM "Members" WHERE "Id" = @id""", ("id", _ana))).Should().Be(3);
        (await ScalarAsync<DateTime>("""SELECT "FirstFailedLoginAt" FROM "Members" WHERE "Id" = @id""", ("id", _ana)))
            .Should().Be(T0.UtcDateTime);
        (await ScalarAsync<DateTime>("""SELECT "LockedUntil" FROM "Members" WHERE "Id" = @id""", ("id", _ana)))
            .Should().Be(lockedUntil.UtcDateTime);
    }

    [Fact]
    public async Task Given_MigratedDatabase_When_MigratingDownToAddSavedSearches_Then_TheColumnsAreGoneAndMembersRemain()
    {
        // Arrange
        await MigrateAsync(AddAccountLockout);
        await InsertMemberAsync(_ana, "ana@student.ro");
        await ExecuteAsync("""UPDATE "Members" SET "FailedLoginCount" = 2, "LockedUntil" = @until WHERE "Id" = @id""",
            ("until", T0.AddMinutes(15)), ("id", _ana));

        // Act
        await MigrateAsync(PreviousMigration);

        // Assert
        var columns = await ColumnsAsync("Members");
        columns.Should().NotContainKey("FailedLoginCount")
            .And.NotContainKey("FirstFailedLoginAt")
            .And.NotContainKey("LockedUntil");
        (await ScalarAsync<long>("""SELECT COUNT(*) FROM "Members" WHERE "Id" = @id""", ("id", _ana))).Should().Be(1);
    }

    private async Task MigrateAsync(string targetMigration)
    {
        var options = new DbContextOptionsBuilder<CampusMarketDbContext>().UseNpgsql(ConnectionString, npgsql => npgsql.UseVector()).Options;
        await using var db = new CampusMarketDbContext(options);
        await db.GetService<IMigrator>().MigrateAsync(targetMigration);
    }

    private async Task InsertMemberAsync(Guid id, string email) =>
        await ExecuteAsync(
            """
            INSERT INTO "Members" ("Id", "Name", "Email", "CreatedAt")
            VALUES (@id, 'Ana Popescu', @email, @createdAt)
            """,
            ("id", id), ("email", email), ("createdAt", T0));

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
}
