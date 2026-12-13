using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.ModelVersions;
using CampusMarket.Api.Infrastructure.Persistence;
using CampusMarket.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace CampusMarket.IntegrationTests.Persistence;

// EfUnitOfWork.CommitAsync turns ONLY a violation of the "one open retraining run" index into
// UniqueConstraintException (the start handler answers 409 from it); every other failed save keeps the
// DbUpdateException of EF Core. The Act is the CommitAsync of the real unit of work of a scope, with the change made
// through the repositories / DbContext of the same scope (no endpoint can save these rows). No HTTP call here.
public sealed class RetrainingUnitOfWorkTests : IntegrationTestBase
{
    private static readonly Guid AdminId = Guid.Parse("33333333-3333-3333-3333-333333333333");
    private static readonly Guid SellerId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly DateTimeOffset CreatedAt = new(2026, 10, 1, 9, 0, 0, TimeSpan.Zero);

    private static RetrainingRun QueuedNow() => RetrainingRun.Queue(AdminId, DateTimeOffset.UtcNow).Value;

    private Task<List<RetrainingRun>> RunsAsync() => QueryDbAsync(db => db.RetrainingRuns.AsNoTracking().ToListAsync());

    [Fact]
    public async Task Given_AnOpenRun_When_CommittingASecondOpenRun_Then_ThrowsUniqueConstraintExceptionWithTheIndexName()
    {
        // Arrange
        var open = QueuedNow();
        await SeedAsync(open);
        await using var scope = Factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<IRetrainingRunRepository>().Add(QueuedNow());
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        // Act
        var act = () => unitOfWork.CommitAsync(CancellationToken.None);

        // Assert
        var thrown = (await act.Should().ThrowAsync<UniqueConstraintException>()).Which;
        thrown.ConstraintName.Should().Be(RetrainingRun.OneOpenIndexName);
        thrown.Message.Should().Be($"A unique constraint was violated ({RetrainingRun.OneOpenIndexName}).");
        var inner = thrown.InnerException.Should().BeOfType<DbUpdateException>().Subject;
        inner.InnerException.Should().BeOfType<PostgresException>().Which.SqlState.Should().Be(PostgresErrorCodes.UniqueViolation);
        (await RunsAsync()).Select(r => r.Id).Should().Equal(open.Id);
    }

    [Fact]
    public async Task Given_AnotherUniqueIndex_When_CommittingADuplicateVersion_Then_TheDbUpdateExceptionIsKept()
    {
        // Arrange: v0 of Category exists (startup); a second v0 breaks IX_ModelVersions_Model_Version.
        await using var scope = Factory.Services.CreateAsyncScope();
        var duplicate = ModelVersion.CreateBuiltIn(MlModel.Category, 0, TestModelVersions.StaleSha, CreatedAt).Value;
        scope.ServiceProvider.GetRequiredService<IModelVersionRepository>().Add(duplicate);
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        // Act
        var act = () => unitOfWork.CommitAsync(CancellationToken.None);

        // Assert
        var thrown = (await act.Should().ThrowAsync<DbUpdateException>()).Which;
        thrown.Should().NotBeOfType<DbUpdateConcurrencyException>();
        var postgres = thrown.InnerException.Should().BeOfType<PostgresException>().Subject;
        postgres.SqlState.Should().Be(PostgresErrorCodes.UniqueViolation);
        postgres.ConstraintName.Should().Be("IX_ModelVersions_Model_Version");
        (await QueryDbAsync(db => db.ModelVersions.CountAsync(v => v.Model == MlModel.Category))).Should().Be(1);
    }

    [Fact]
    public async Task Given_AForeignKeyViolation_When_CommittingAnArtifactWithoutItsVersion_Then_TheDbUpdateExceptionIsKept()
    {
        // Arrange
        var content = TestModelVersions.ShippedBytes(MlModel.Spam);
        var notSaved = TestModelVersions.Accepted(MlModel.Spam, 1, content, ModelSettings.None);
        await using var scope = Factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<IModelArtifactRepository>().Add(TestModelVersions.ArtifactOf(notSaved, content));
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        // Act
        var act = () => unitOfWork.CommitAsync(CancellationToken.None);

        // Assert
        var thrown = (await act.Should().ThrowAsync<DbUpdateException>()).Which;
        thrown.InnerException.Should().BeOfType<PostgresException>().Which.SqlState.Should().Be(PostgresErrorCodes.ForeignKeyViolation);
        (await QueryDbAsync(db => db.ModelArtifacts.CountAsync())).Should().Be(0);
    }

    [Fact]
    public async Task Given_AConcurrentEdit_When_Committing_Then_TheDbUpdateConcurrencyExceptionIsKept()
    {
        // Arrange: the listing is loaded, another user changes it, then this scope saves its own change.
        var listing = Listing.Create(new Listing.NewListing(SellerId, "Manual POO", Category.Textbook, Condition.Good, 50m, CreatedAt)).Value;
        await SeedAsync(listing);
        await using var scope = Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CampusMarketDbContext>();
        var tracked = await db.Set<Listing>().SingleAsync();
        await QueryDbAsync(other => other.Database.ExecuteSqlRawAsync("""UPDATE "Listings" SET "Version" = "Version" + 1"""));
        tracked.Publish(CreatedAt.AddDays(30));
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        // Act
        var act = () => unitOfWork.CommitAsync(CancellationToken.None);

        // Assert
        var thrown = (await act.Should().ThrowAsync<DbUpdateConcurrencyException>()).Which;
        thrown.InnerException.Should().BeNull();
        var saved = await QueryDbAsync(d => d.Set<Listing>().AsNoTracking().SingleAsync());
        saved.Status.Should().Be(ListingStatus.Draft);
        saved.Version.Should().Be(2);
    }
}
