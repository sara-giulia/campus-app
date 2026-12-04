using CampusMarket.Api.Domain.ModelVersions;
using CampusMarket.Api.Infrastructure.Persistence;
using CampusMarket.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CampusMarket.IntegrationTests.Persistence;

// The retraining that saves artifacts and runs is not built yet, so no endpoint reaches
// EfModelArtifactRepository.Add or CampusMarketDbContext.RetrainingRuns: these tests use them directly
// on the test database, the way RepositoryTests does.
public sealed class ModelVersionPersistenceTests : IntegrationTestBase
{
    private static readonly Guid AdminId = Guid.Parse("33333333-3333-3333-3333-333333333333");
    private static readonly DateTimeOffset RequestedAt = new(2026, 11, 1, 9, 0, 0, TimeSpan.Zero);

    private AsyncServiceScope NewScope(out CampusMarketDbContext db)
    {
        var scope = Factory.Services.CreateAsyncScope();
        db = scope.ServiceProvider.GetRequiredService<CampusMarketDbContext>();
        return scope;
    }

    [Fact]
    public async Task Given_AcceptedVersion_When_AddingItsArtifactThroughTheRepository_Then_ItsContentIsSaved()
    {
        // Arrange
        var content = TestModelVersions.ShippedBytes(MlModel.Category);
        var accepted = TestModelVersions.Accepted(MlModel.Category, 1, content, ModelSettings.None);
        await SeedAsync(accepted);
        var artifact = TestModelVersions.ArtifactOf(accepted, content);
        await using var scope = NewScope(out var db);
        var repository = new EfModelArtifactRepository(db);

        // Act
        repository.Add(artifact);
        await db.SaveChangesAsync();

        // Assert
        await using var readScope = NewScope(out var readDb);
        var reader = new EfModelArtifactRepository(readDb);
        (await reader.GetContentAsync(accepted.Id)).Should().Equal(content);
        (await reader.GetContentAsync(Guid.NewGuid())).Should().BeNull();
        (await QueryDbAsync(d => d.ModelArtifacts.Select(a => a.VersionId).ToListAsync())).Should().Equal(accepted.Id);
    }

    [Fact]
    public async Task Given_FailedRetrainingRun_When_SavingItThroughTheRetrainingRunsSet_Then_EveryFieldIsReadBack()
    {
        // Arrange
        var run = RetrainingRun.Queue(AdminId, RequestedAt).Value;
        run.Start(RequestedAt.AddMinutes(1), """{"category":{"Textbook":3}}""");
        run.ReportProgress(RetrainingStage.TrainingSpam, 40);
        run.Fail("Not enough feedback examples.", RequestedAt.AddMinutes(5));
        await using var scope = NewScope(out var db);

        // Act
        db.RetrainingRuns.Add(run);
        await db.SaveChangesAsync();

        // Assert
        var saved = await QueryDbAsync(d => d.RetrainingRuns.AsNoTracking().SingleAsync());
        saved.Id.Should().Be(run.Id);
        saved.RequestedBy.Should().Be(AdminId);
        saved.RequestedAt.Should().Be(RequestedAt);
        saved.StartedAt.Should().Be(RequestedAt.AddMinutes(1));
        saved.FinishedAt.Should().Be(RequestedAt.AddMinutes(5));
        saved.Status.Should().Be(RetrainingRunStatus.Failed);
        saved.Stage.Should().Be(RetrainingStage.TrainingSpam);
        saved.Progress.Should().Be(40);
        saved.Error.Should().Be("Not enough feedback examples.");
        saved.ExampleCounts.Should().Be("""{"category": {"Textbook": 3}}""");
    }
}
