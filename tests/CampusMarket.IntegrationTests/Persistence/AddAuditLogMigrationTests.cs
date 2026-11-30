using CampusMarket.Api.Infrastructure.Persistence;
using CampusMarket.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

namespace CampusMarket.IntegrationTests.Persistence;

// Runs the migrations by hand on a database of its own (never the one of a test host), so data can be
// inserted between the migration before AddAuditLog and AddAuditLog itself.
public sealed class AddAuditLogMigrationTests : IAsyncLifetime
{
    private const string PreviousMigration = "20261130003631_AddListingCustomPickup";
    private const string AddAuditLog = "20261130112935_AddAuditLog";

    private static readonly DateTimeOffset T0 = new(2026, 10, 1, 9, 0, 0, TimeSpan.Zero);

    private readonly string _database = $"campusmarket_migration_{Guid.NewGuid():N}";
    private readonly Guid _member = Guid.NewGuid();
    private string ConnectionString => SharedPostgres.ConnectionStringFor(_database);

    public Task InitializeAsync() => Task.CompletedTask;

    public Task DisposeAsync()
    {
        SharedPostgres.DropDatabase(_database);
        return Task.CompletedTask;
    }

    [Fact]
    public async Task Given_MigrationToAddAuditLog_When_ReadingTheSchema_Then_TableHasTheColumns()
    {
        // Act
        await MigrateAsync(AddAuditLog);

        // Assert
        var columns = await ColumnsAsync("AuditEntries");
        columns.Should().BeEquivalentTo(new Dictionary<string, (string Type, int? Length, string Nullable)>
        {
            ["Id"] = ("uuid", null, "NO"),
            ["OccurredAt"] = ("timestamp with time zone", null, "NO"),
            ["ActorId"] = ("uuid", null, "YES"),
            ["ActorRole"] = ("character varying", 16, "NO"),
            ["Action"] = ("character varying", 64, "NO"),
            ["TargetType"] = ("character varying", 32, "NO"),
            ["TargetId"] = ("character varying", 64, "NO"),
            ["Details"] = ("character varying", 1000, "YES"),
        });
        (await ScalarAsync<long>("""SELECT COUNT(*) FROM "AuditEntries" """)).Should().Be(0);
    }

    [Fact]
    public async Task Given_MigrationToAddAuditLog_When_ReadingTheIndexes_Then_TheFourIndexesExistAndOccurredAtIsDescending()
    {
        // Act
        await MigrateAsync(AddAuditLog);

        // Assert
        var indexes = await IndexesAsync("AuditEntries");
        indexes.Keys.Should().BeEquivalentTo(
            "PK_AuditEntries",
            "IX_AuditEntries_OccurredAt",
            "IX_AuditEntries_ActorId_OccurredAt",
            "IX_AuditEntries_TargetType_TargetId_OccurredAt",
            "IX_AuditEntries_Action_OccurredAt");
        indexes["IX_AuditEntries_OccurredAt"].Should().Contain("(\"OccurredAt\" DESC)");
        indexes["IX_AuditEntries_ActorId_OccurredAt"].Should().Contain("(\"ActorId\", \"OccurredAt\")");
        indexes["IX_AuditEntries_TargetType_TargetId_OccurredAt"].Should().Contain("(\"TargetType\", \"TargetId\", \"OccurredAt\")");
        indexes["IX_AuditEntries_Action_OccurredAt"].Should().Contain("(\"Action\", \"OccurredAt\")");
        indexes.Values.Should().OnlyContain(definition =>
            !definition.Contains("UNIQUE") || definition.Contains("\"PK_AuditEntries\""));
    }

    [Fact]
    public async Task Given_MigrationToAddAuditLog_When_InsertingAnEntryForAnUnknownActorAndTarget_Then_ItIsAcceptedBecauseThereIsNoForeignKey()
    {
        // Arrange
        await MigrateAsync(AddAuditLog);

        // Act
        await InsertEntryAsync(actorId: Guid.NewGuid(), targetId: Guid.NewGuid().ToString());

        // Assert
        (await ScalarAsync<long>(
            "SELECT COUNT(*) FROM pg_constraint WHERE conrelid = '\"AuditEntries\"'::regclass AND contype = 'f'"))
            .Should().Be(0);
        (await ScalarAsync<long>("""SELECT COUNT(*) FROM "AuditEntries" """)).Should().Be(1);
    }

    [Fact]
    public async Task Given_EntryAboutAMember_When_DeletingTheMember_Then_TheEntryStays()
    {
        // Arrange
        await MigrateAsync(PreviousMigration);
        await InsertMemberAsync();
        await MigrateAsync(AddAuditLog);
        await InsertEntryAsync(actorId: _member, targetId: _member.ToString());

        // Act
        await ExecuteAsync("""DELETE FROM "Members" WHERE "Id" = @id""", ("id", _member));

        // Assert
        (await ScalarAsync<long>("""SELECT COUNT(*) FROM "Members" """)).Should().Be(0);
        (await ScalarAsync<long>(
            """SELECT COUNT(*) FROM "AuditEntries" WHERE "ActorId" = @id AND "TargetId" = @target""",
            ("id", _member), ("target", _member.ToString()))).Should().Be(1);
    }

    [Fact]
    public async Task Given_SystemEntryWithoutActorAndDetails_When_Inserting_Then_NullsAreAccepted()
    {
        // Arrange
        await MigrateAsync(AddAuditLog);

        // Act
        await ExecuteAsync(
            """
            INSERT INTO "AuditEntries" ("Id", "OccurredAt", "ActorId", "ActorRole", "Action", "TargetType", "TargetId", "Details")
            VALUES (@id, @occurredAt, NULL, 'System', 'PaymentSucceeded', 'Payment', @target, NULL)
            """,
            ("id", Guid.NewGuid()), ("occurredAt", T0), ("target", Guid.NewGuid().ToString()));

        // Assert
        (await ScalarAsync<long>(
            """SELECT COUNT(*) FROM "AuditEntries" WHERE "ActorId" IS NULL AND "Details" IS NULL""")).Should().Be(1);
    }

    [Fact]
    public async Task Given_MembersAndEntries_When_MigratingDownToPreviousMigration_Then_TableIsGoneAndMembersRemain()
    {
        // Arrange
        await MigrateAsync(PreviousMigration);
        await InsertMemberAsync();
        await MigrateAsync(AddAuditLog);
        await InsertEntryAsync(actorId: _member, targetId: _member.ToString());

        // Act
        await MigrateAsync(PreviousMigration);

        // Assert
        (await ScalarAsync<long>(
            "SELECT COUNT(*) FROM information_schema.tables WHERE table_name = 'AuditEntries'")).Should().Be(0);
        (await ScalarAsync<long>("""SELECT COUNT(*) FROM "Members" """)).Should().Be(1);
    }

    private async Task MigrateAsync(string targetMigration)
    {
        var options = new DbContextOptionsBuilder<CampusMarketDbContext>().UseNpgsql(ConnectionString, npgsql => npgsql.UseVector()).Options;
        await using var db = new CampusMarketDbContext(options);
        await db.GetService<IMigrator>().MigrateAsync(targetMigration);
    }

    private async Task InsertMemberAsync() =>
        await ExecuteAsync(
            """
            INSERT INTO "Members" ("Id", "Name", "Email", "CreatedAt")
            VALUES (@id, 'Ana Popescu', 'ana@student.ro', @createdAt)
            """,
            ("id", _member), ("createdAt", T0));

    private async Task InsertEntryAsync(Guid actorId, string targetId) =>
        await ExecuteAsync(
            """
            INSERT INTO "AuditEntries" ("Id", "OccurredAt", "ActorId", "ActorRole", "Action", "TargetType", "TargetId", "Details")
            VALUES (@id, @occurredAt, @actor, 'Admin', 'MemberSuspended', 'Member', @target, 'until=permanent')
            """,
            ("id", Guid.NewGuid()), ("occurredAt", T0), ("actor", actorId), ("target", targetId));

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
