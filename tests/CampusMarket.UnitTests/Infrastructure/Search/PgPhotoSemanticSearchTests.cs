using CampusMarket.Api.Common.Search;
using CampusMarket.Api.Infrastructure.Persistence;
using CampusMarket.Api.Infrastructure.Search;
using CampusMarket.UnitTests.Fakes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CampusMarket.UnitTests.Infrastructure.Search;

// Only the error path: the happy path goes through pgvector and lives in the integration tests.
public sealed class PgPhotoSemanticSearchTests
{
    private readonly ConcurrentFakeLogger<PgPhotoSemanticSearch> _logger = new();

    [Fact]
    public async Task Given_DbContextIsDisposed_When_Finding_Then_LogsFailedAndReturnsEmpty()
    {
        var options = new DbContextOptionsBuilder<CampusMarketDbContext>()
            .UseNpgsql("Host=127.0.0.1;Port=1;Database=x;Username=x;Password=x", o => o.UseVector())
            .Options;
        var db = new CampusMarketDbContext(options);
        await db.DisposeAsync();
        var embedder = new FakeImageEmbedder();
        var search = new PgPhotoSemanticSearch(db, embedder, _logger);

        var result = await search.FindAsync(new float[ImageEmbedding.Dimensions], candidates: 10, minSimilarity: 0.5, CancellationToken.None);

        result.Should().BeEmpty();
        _logger.Entries.Should().Contain(e =>
            e.Level == LogLevel.Error && e.Message.Contains("Search by photo failed", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Given_CancelledToken_When_Finding_Then_RethrowsOperationCanceledException()
    {
        var options = new DbContextOptionsBuilder<CampusMarketDbContext>()
            .UseNpgsql("Host=127.0.0.1;Port=1;Database=x;Username=x;Password=x", o => o.UseVector())
            .Options;
        using var db = new CampusMarketDbContext(options);
        var embedder = new FakeImageEmbedder();
        var search = new PgPhotoSemanticSearch(db, embedder, _logger);
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        var act = async () => await search.FindAsync(new float[ImageEmbedding.Dimensions], 10, 0.5, cts.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
    }
}
