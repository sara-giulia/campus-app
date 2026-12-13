using CampusMarket.Api.Common.Search;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Infrastructure.Background;
using CampusMarket.Api.Infrastructure.Persistence;
using CampusMarket.Api.Infrastructure.Search;
using CampusMarket.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CampusMarket.IntegrationTests.Listings;

// End-to-end tests for ListingTitleIndexer: every branch of IndexPendingAsync and SaveAsync, against the
// real Postgres schema through CampusMarketDbContext. The indexer talks to IClipTextEmbedder, which is
// stubbed by FakeClipTextEmbedder (the 512-d vector space never touches a model file).
public sealed class ListingTitleIndexerTests : IntegrationTestBase
{
    private static readonly DateTimeOffset CreatedAt = new(2026, 10, 1, 9, 0, 0, TimeSpan.Zero);

    private async Task<Listing> SeedPublishedAsync(string title = "Manual POO")
    {
        var seller = Member.Create("Ion", $"ion{Guid.NewGuid():N}@student.ro", CreatedAt).Value;
        var listing = Listing.Create(new Listing.NewListing(seller.Id, title, Category.Textbook, Condition.Good, 40m, CreatedAt)).Value;
        listing.Publish(DateTimeOffset.UtcNow.AddDays(30).ToMicroseconds());
        await SeedAsync(seller, listing);
        return listing;
    }

    private async Task SeedTitleEmbeddingAsync(Guid listingId, float[] vector, string model, string textHash)
    {
        var row = ListingTitleEmbedding.Create(listingId, vector, model, textHash, CreatedAt);
        await SeedAsync(row);
    }

    // The options come from the host that runs the pass (Factory, or a copy with its own Search:Indexing
    // settings), so a test changes the batch size only for its own host.
    private async Task<int> IndexOnceAsync(IClipTextEmbedder embedder, IServiceProvider? hostServices = null)
    {
        await using var scope = (hostServices ?? Factory.Services).CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CampusMarketDbContext>();
        var indexer = new ListingTitleIndexer(
            db, embedder,
            scope.ServiceProvider.GetRequiredService<TimeProvider>(),
            scope.ServiceProvider.GetRequiredService<IOptions<IndexingOptions>>(),
            scope.ServiceProvider.GetRequiredService<ILogger<ListingTitleIndexer>>());
        return await indexer.IndexPendingAsync(CancellationToken.None);
    }

    [Fact]
    public async Task Given_NoActiveListings_When_Indexing_Then_ReturnsZero()
    {
        var embedder = new FakeClipTextEmbedder();

        var indexed = await IndexOnceAsync(embedder);

        indexed.Should().Be(0);
        embedder.Calls.Should().Be(0);
    }

    [Fact]
    public async Task Given_ActiveListingWithoutTitleEmbedding_When_Indexing_Then_AddsEmbeddingAndReturnsOne()
    {
        var listing = await SeedPublishedAsync("Laptop Dell");
        var embedder = new FakeClipTextEmbedder { Vector = FakeImageEmbedder.UnitVectorAt(3) };

        var indexed = await IndexOnceAsync(embedder);

        indexed.Should().Be(1);
        embedder.Calls.Should().Be(1);
        var rows = await QueryDbAsync(db => db.Set<ListingTitleEmbedding>().AsNoTracking().ToListAsync());
        rows.Should().ContainSingle();
        rows[0].ListingId.Should().Be(listing.Id);
        rows[0].Model.Should().Be(FakeClipTextEmbedder.Name);
        rows[0].TextHash.Should().Be(ListingTitleEmbedding.HashOf("Laptop Dell"));
    }

    [Fact]
    public async Task Given_UnchangedTitleAndModel_When_Indexing_Then_LeavesRowAndReturnsZero()
    {
        var listing = await SeedPublishedAsync("Casti wireless");
        await SeedTitleEmbeddingAsync(
            listing.Id, FakeImageEmbedder.UnitVectorAt(0),
            FakeClipTextEmbedder.Name, ListingTitleEmbedding.HashOf("Casti wireless"));
        var embedder = new FakeClipTextEmbedder();

        var indexed = await IndexOnceAsync(embedder);

        indexed.Should().Be(0);
        embedder.Calls.Should().Be(0);
    }

    [Fact]
    public async Task Given_RowFromOtherModel_When_Indexing_Then_ReplacesItAndReturnsOne()
    {
        var listing = await SeedPublishedAsync("Manual POO");
        await SeedTitleEmbeddingAsync(
            listing.Id, FakeImageEmbedder.UnitVectorAt(0),
            "other-model@1", ListingTitleEmbedding.HashOf("Manual POO"));
        var embedder = new FakeClipTextEmbedder { Vector = FakeImageEmbedder.UnitVectorAt(7) };

        var indexed = await IndexOnceAsync(embedder);

        indexed.Should().Be(1);
        embedder.Calls.Should().Be(1);
        var rows = await QueryDbAsync(db => db.Set<ListingTitleEmbedding>().AsNoTracking().ToListAsync());
        rows.Should().ContainSingle();
        rows[0].ListingId.Should().Be(listing.Id);
        rows[0].Model.Should().Be(FakeClipTextEmbedder.Name);
    }

    [Fact]
    public async Task Given_RowWithStaleTextHash_When_Indexing_Then_ReplacesItAndReturnsOne()
    {
        var listing = await SeedPublishedAsync("Laptop Dell");
        // Same model, different hash → the title changed since the last pass.
        await SeedTitleEmbeddingAsync(
            listing.Id, FakeImageEmbedder.UnitVectorAt(0),
            FakeClipTextEmbedder.Name, "deadbeef");
        var embedder = new FakeClipTextEmbedder { Vector = FakeImageEmbedder.UnitVectorAt(2) };

        var indexed = await IndexOnceAsync(embedder);

        indexed.Should().Be(1);
        embedder.Calls.Should().Be(1);
        var rows = await QueryDbAsync(db => db.Set<ListingTitleEmbedding>().AsNoTracking().ToListAsync());
        rows.Should().ContainSingle();
        rows[0].TextHash.Should().Be(ListingTitleEmbedding.HashOf("Laptop Dell"));
    }

    [Fact]
    public async Task Given_HiddenListing_When_Indexing_Then_IgnoresIt()
    {
        var listing = await SeedPublishedAsync();
        await using (var scope = Factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CampusMarketDbContext>();
            var l = await db.Set<Listing>().SingleAsync(x => x.Id == listing.Id);
            l.Hide();
            await db.SaveChangesAsync();
        }

        var embedder = new FakeClipTextEmbedder();
        var indexed = await IndexOnceAsync(embedder);

        indexed.Should().Be(0);
        embedder.Calls.Should().Be(0);
    }

    // Covers the DbUpdateException catch: the listing disappears between the main query and SaveChanges,
    // so the embedding row's foreign key is dangling and SaveChangesAsync throws.
    [Fact]
    public async Task Given_ListingDeletedBetweenQueryAndSave_When_Indexing_Then_LogsSkippedAndReturnsZero()
    {
        var listing = await SeedPublishedAsync();
        var deleting = new DeletingListingDuringEmbedEmbedder(Factory, listing.Id);

        var indexed = await IndexOnceAsync(deleting);

        indexed.Should().Be(0);
        deleting.Calls.Should().Be(1);
        (await QueryDbAsync(db => db.Set<ListingTitleEmbedding>().CountAsync())).Should().Be(0);
    }

    private sealed class DeletingListingDuringEmbedEmbedder : IClipTextEmbedder
    {
        private readonly CampusMarketApiFactory _factory;
        private readonly Guid _listingId;
        private int _calls;

        public DeletingListingDuringEmbedEmbedder(CampusMarketApiFactory factory, Guid listingId)
        {
            _factory = factory;
            _listingId = listingId;
        }

        public string ModelName => FakeClipTextEmbedder.Name;

        public int Calls => Volatile.Read(ref _calls);

        public float[] Embed(string text)
        {
            Interlocked.Increment(ref _calls);
            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<CampusMarketDbContext>();
            var l = db.Set<Listing>().Single(x => x.Id == _listingId);
            db.Set<Listing>().Remove(l);
            db.SaveChanges();
            return FakeImageEmbedder.UnitVectorAt(0);
        }
    }

    // Covers the "indexed >= batch size" break inside the loop: two Active listings, and a copy of the API
    // on the same database with Search:Indexing:TitleBatchSize 1 (only this host; the other tests, which run
    // in parallel, keep the default). The indexer stops after the first and returns 1.
    [Fact]
    public async Task Given_BatchSizeOne_When_TwoListingsPending_Then_StopsAfterOne()
    {
        // Arrange
        await SeedPublishedAsync("Prima carte");
        await SeedPublishedAsync("A doua carte");
        await using var api = Factory.WithWebHostBuilder(builder =>
            builder.UseSetting($"{IndexingOptions.SectionName}:{nameof(IndexingOptions.TitleBatchSize)}", "1"));
        api.Services.GetRequiredService<IOptions<IndexingOptions>>().Value.TitleBatchSize.Should().Be(1);
        Factory.Services.GetRequiredService<IOptions<IndexingOptions>>().Value.TitleBatchSize.Should().Be(new IndexingOptions().TitleBatchSize);
        var embedder = new FakeClipTextEmbedder { Vector = FakeImageEmbedder.UnitVectorAt(4) };

        // Act
        var indexed = await IndexOnceAsync(embedder, api.Services);

        // Assert
        indexed.Should().Be(1);
        embedder.Calls.Should().Be(1);
        (await QueryDbAsync(db => db.Set<ListingTitleEmbedding>().CountAsync())).Should().Be(1);
    }
}
