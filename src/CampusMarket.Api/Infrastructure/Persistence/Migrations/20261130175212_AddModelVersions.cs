using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CampusMarket.Api.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261130175212_AddModelVersions : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<decimal>(
            name: "Price",
            table: "TrainingExamples",
            type: "numeric",
            nullable: true);

        // The examples saved before this migration get the price their listing has now (the Spam model reads
        // the price). Examples whose listing was deleted keep a null price (no foreign key on purpose).
        migrationBuilder.Sql("""
            UPDATE "TrainingExamples" AS e
            SET "Price" = l."Price"
            FROM "Listings" AS l
            WHERE l."Id" = e."ListingId" AND e."Price" IS NULL;
            """);

        migrationBuilder.CreateTable(
            name: "ModelVersions",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Model = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                Version = table.Column<int>(type: "integer", nullable: false),
                Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                IsActive = table.Column<bool>(type: "boolean", nullable: false),
                RunId = table.Column<Guid>(type: "uuid", nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                Algorithm = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                Settings = table.Column<string>(type: "jsonb", nullable: false),
                Metrics = table.Column<string>(type: "jsonb", nullable: true),
                GateReasons = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                TrainRowCount = table.Column<int>(type: "integer", nullable: true),
                FeedbackRowCount = table.Column<int>(type: "integer", nullable: true),
                DatasetSha256 = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                ModelSha256 = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                ActivatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                ActivatedBy = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ModelVersions", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "RetrainingRuns",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                RequestedBy = table.Column<Guid>(type: "uuid", nullable: false),
                RequestedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                StartedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                FinishedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                Stage = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                Progress = table.Column<int>(type: "integer", nullable: false),
                Error = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                ExampleCounts = table.Column<string>(type: "jsonb", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_RetrainingRuns", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "ModelArtifacts",
            columns: table => new
            {
                VersionId = table.Column<Guid>(type: "uuid", nullable: false),
                Content = table.Column<byte[]>(type: "bytea", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ModelArtifacts", x => x.VersionId);
                table.ForeignKey(
                    name: "FK_ModelArtifacts_ModelVersions_VersionId",
                    column: x => x.VersionId,
                    principalTable: "ModelVersions",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_ModelVersions_Model_Active",
            table: "ModelVersions",
            column: "Model",
            unique: true,
            filter: "\"IsActive\"");

        migrationBuilder.CreateIndex(
            name: "IX_ModelVersions_Model_Version",
            table: "ModelVersions",
            columns: new[] { "Model", "Version" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_RetrainingRuns_RequestedAt",
            table: "RetrainingRuns",
            column: "RequestedAt",
            descending: new bool[0]);

        // At most ONE retraining run Queued or Running at a time: a unique index on a constant, limited to
        // the open runs (EF cannot express it, see RetrainingRunConfiguration.OpenRunIndexName). A unique
        // index on "Status" with this filter would still allow one Queued and one Running run together.
        migrationBuilder.Sql("""
            CREATE UNIQUE INDEX "IX_RetrainingRuns_OneOpen"
            ON "RetrainingRuns" ((true))
            WHERE "Status" IN ('Queued', 'Running');
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""DROP INDEX IF EXISTS "IX_RetrainingRuns_OneOpen";""");

        migrationBuilder.DropTable(
            name: "ModelArtifacts");

        migrationBuilder.DropTable(
            name: "RetrainingRuns");

        migrationBuilder.DropTable(
            name: "ModelVersions");

        migrationBuilder.DropColumn(
            name: "Price",
            table: "TrainingExamples");
    }
}
