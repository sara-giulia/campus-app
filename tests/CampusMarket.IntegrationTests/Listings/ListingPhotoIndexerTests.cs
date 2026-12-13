using System.Net.Http.Headers;
using CampusMarket.Api.Common.Search;
using CampusMarket.Api.Common.Storage;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Domain.Photos;
using CampusMarket.Api.Infrastructure.Persistence;
using CampusMarket.Api.Infrastructure.Search;
using CampusMarket.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace CampusMarket.IntegrationTests.Listings;

public sealed class ListingPhotoIndexerTests : IntegrationTestBase
{
    private static readonly DateTimeOffset CreatedAt = new(2026, 10, 1, 9, 0, 0, TimeSpan.Zero);
    private static readonly byte[] PngImage = TestImages.Png(40, 30);

    private async Task<(Member Seller, Listing Listing)> SeedPublishedAsync()
    {
        var seller = Member.Create("Ion", $"ion{Guid.NewGuid():N}@student.ro", CreatedAt).Value;
        var listing = Listing.Create(new Listing.NewListing(seller.Id, "Manual", Category.Textbook, Condition.Good, 40m, CreatedAt)).Value;
        listing.Publish(DateTimeOffset.UtcNow.AddDays(30).ToMicroseconds());
        await SeedAsync(seller, listing);
        return (seller, listing);
    }

    // Seeds a Photo row and its file into storage for a listing.
    private async Task<Photo> SeedPhotoWithFileAsync(Listing listing)
    {
        var photo = Photo.Create(listing, new ProcessedPhoto(PngImage, [0x01]), CreatedAt);
        await SeedAsync(photo);
        var path = Path.Combine(Factory.PhotosPath, listing.Id.ToString(), photo.FileName);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await File.WriteAllBytesAsync(path, PngImage);
        return photo;
    }

    private async Task<int> IndexOnceAsync(IImageEmbedder embedder, IPhotoStorage? storageOverride = null)
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CampusMarketDbContext>();
        var storage = storageOverride ?? scope.ServiceProvider.GetRequiredService<IPhotoStorage>();
        var indexer = new ListingPhotoIndexer(
            db, embedder, storage, scope.ServiceProvider.GetRequiredService<TimeProvider>(),
            scope.ServiceProvider.GetRequiredService<ILogger<ListingPhotoIndexer>>());
        return await indexer.IndexPendingAsync(CancellationToken.None);
    }

    [Fact]
    public async Task Given_NoPendingPhotos_When_Indexing_Then_ReturnsZero()
    {
        var embedder = new FakeImageEmbedder();

        var indexed = await IndexOnceAsync(embedder);

        indexed.Should().Be(0);
        embedder.Calls.Should().Be(0);
    }

    [Fact]
    public async Task Given_ActiveListingPhotoWithoutEmbedding_When_Indexing_Then_AddsEmbeddingAndReturnsOne()
    {
        var (_, listing) = await SeedPublishedAsync();
        var photo = await SeedPhotoWithFileAsync(listing);
        var embedder = new FakeImageEmbedder();

        var indexed = await IndexOnceAsync(embedder);

        indexed.Should().Be(1);
        embedder.Calls.Should().Be(1);
        var rows = await QueryDbAsync(db => db.Set<ListingPhotoEmbedding>().AsNoTracking().ToListAsync());
        rows.Should().ContainSingle();
        rows[0].PhotoId.Should().Be(photo.Id);
        rows[0].ListingId.Should().Be(listing.Id);
        rows[0].Model.Should().Be(FakeImageEmbedder.Name);
    }

    [Fact]
    public async Task Given_RowFromOtherModel_When_Indexing_Then_ReplacesItWithCurrentModel()
    {
        var (_, listing) = await SeedPublishedAsync();
        var photo = await SeedPhotoWithFileAsync(listing);
        var old = ListingPhotoEmbedding.Create(photo.Id, listing.Id, FakeImageEmbedder.UnitVectorAt(5), "other-model@1", CreatedAt);
        await SeedAsync(old);

        var embedder = new FakeImageEmbedder();
        var indexed = await IndexOnceAsync(embedder);

        indexed.Should().Be(1);
        var rows = await QueryDbAsync(db => db.Set<ListingPhotoEmbedding>().AsNoTracking().ToListAsync());
        rows.Should().ContainSingle();
        rows[0].Model.Should().Be(FakeImageEmbedder.Name);
    }

    [Fact]
    public async Task Given_StorageReturnsNull_When_Indexing_Then_SkipsPhotoAndReturnsZero()
    {
        var (_, listing) = await SeedPublishedAsync();
        await SeedPhotoWithFileAsync(listing);
        // Delete the file after the row is inserted: OpenReadAsync will return null.
        foreach (var file in Directory.GetFiles(Path.Combine(Factory.PhotosPath, listing.Id.ToString())))
            File.Delete(file);

        var embedder = new FakeImageEmbedder();
        var indexed = await IndexOnceAsync(embedder);

        indexed.Should().Be(0);
        embedder.Calls.Should().Be(0);
        (await QueryDbAsync(db => db.Set<ListingPhotoEmbedding>().CountAsync())).Should().Be(0);
    }

    [Fact]
    public async Task Given_StorageThrows_When_Indexing_Then_SkipsPhotoAndReturnsZero()
    {
        var (_, listing) = await SeedPublishedAsync();
        await SeedPhotoWithFileAsync(listing);

        var embedder = new FakeImageEmbedder();
        var indexed = await IndexOnceAsync(embedder, new OpenReadThrowingPhotoStorage());

        indexed.Should().Be(0);
        embedder.Calls.Should().Be(0);
        (await QueryDbAsync(db => db.Set<ListingPhotoEmbedding>().CountAsync())).Should().Be(0);
    }

    private sealed class OpenReadThrowingPhotoStorage : IPhotoStorage
    {
        public Task SaveAsync(Guid listingId, string fileName, byte[] content, string contentType, CancellationToken ct = default) =>
            Task.CompletedTask;

        public Task<Stream?> OpenReadAsync(Guid listingId, string fileName, CancellationToken ct = default) =>
            throw new IOException("disk read failure");

        public Task DeleteAsync(Guid listingId, string fileName, CancellationToken ct = default) => Task.CompletedTask;

        public Task DeleteListingAsync(Guid listingId, CancellationToken ct = default) => Task.CompletedTask;

        public string? TryGetPublicUrl(Guid listingId, string fileName) => null;
    }

    [Fact]
    public async Task Given_EmbedderFails_When_Indexing_Then_SkipsPhotoAndReturnsZero()
    {
        var (_, listing) = await SeedPublishedAsync();
        await SeedPhotoWithFileAsync(listing);

        var embedder = new FakeImageEmbedder { FailWith = Error.Validation("Photo.ModelFailed", "boom") };
        var indexed = await IndexOnceAsync(embedder);

        indexed.Should().Be(0);
        embedder.Calls.Should().Be(1);
        (await QueryDbAsync(db => db.Set<ListingPhotoEmbedding>().CountAsync())).Should().Be(0);
    }

    // Covers the DbUpdateException catch: the photo row disappears between the main query and SaveChanges,
    // so the new embedding's foreign key is left dangling and the save fails. The indexer logs it and returns 0.
    [Fact]
    public async Task Given_PhotoDeletedBetweenQueryAndSave_When_Indexing_Then_LogsSaveFailedAndReturnsZero()
    {
        var (_, listing) = await SeedPublishedAsync();
        var photo = await SeedPhotoWithFileAsync(listing);
        var deleting = new DeletingPhotoDuringEmbedEmbedder(Factory, photo.Id);

        var indexed = await IndexOnceAsync(deleting);

        indexed.Should().Be(0);
        deleting.Calls.Should().Be(1);
        (await QueryDbAsync(db => db.Set<ListingPhotoEmbedding>().CountAsync())).Should().Be(0);
    }

    private sealed class DeletingPhotoDuringEmbedEmbedder : IImageEmbedder
    {
        private readonly CampusMarketApiFactory _factory;
        private readonly Guid _photoId;
        private int _calls;

        public DeletingPhotoDuringEmbedEmbedder(CampusMarketApiFactory factory, Guid photoId)
        {
            _factory = factory;
            _photoId = photoId;
        }

        public string ModelName => FakeImageEmbedder.Name;

        public int Calls => Volatile.Read(ref _calls);

        public Result<float[]> Embed(byte[] image)
        {
            Interlocked.Increment(ref _calls);
            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<CampusMarketDbContext>();
            var photo = db.Set<Photo>().Single(p => p.Id == _photoId);
            db.Set<Photo>().Remove(photo);
            db.SaveChanges();
            return FakeImageEmbedder.UnitVectorAt(0);
        }
    }

    // Covers the "rowExists but row is null" branch: another process deleted the stale embedding between the
    // main query and FindAsync, so the indexer adds a new row for the current model.
    [Fact]
    public async Task Given_StaleEmbeddingRemovedBetweenQueryAndFind_When_Indexing_Then_AddsNewRowAndReturnsOne()
    {
        var (_, listing) = await SeedPublishedAsync();
        var photo = await SeedPhotoWithFileAsync(listing);
        var stale = ListingPhotoEmbedding.Create(photo.Id, listing.Id, FakeImageEmbedder.UnitVectorAt(5), "other-model@1", CreatedAt);
        await SeedAsync(stale);
        var deleting = new DeletingEmbeddingDuringEmbedEmbedder(Factory, photo.Id);

        var indexed = await IndexOnceAsync(deleting);

        indexed.Should().Be(1);
        deleting.Calls.Should().Be(1);
        var rows = await QueryDbAsync(db => db.Set<ListingPhotoEmbedding>().AsNoTracking().ToListAsync());
        rows.Should().ContainSingle();
        rows[0].PhotoId.Should().Be(photo.Id);
        rows[0].Model.Should().Be(FakeImageEmbedder.Name);
    }

    private sealed class DeletingEmbeddingDuringEmbedEmbedder : IImageEmbedder
    {
        private readonly CampusMarketApiFactory _factory;
        private readonly Guid _photoId;
        private int _calls;

        public DeletingEmbeddingDuringEmbedEmbedder(CampusMarketApiFactory factory, Guid photoId)
        {
            _factory = factory;
            _photoId = photoId;
        }

        public string ModelName => FakeImageEmbedder.Name;

        public int Calls => Volatile.Read(ref _calls);

        public Result<float[]> Embed(byte[] image)
        {
            Interlocked.Increment(ref _calls);
            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<CampusMarketDbContext>();
            var existing = db.Set<ListingPhotoEmbedding>().Single(e => e.PhotoId == _photoId);
            db.Set<ListingPhotoEmbedding>().Remove(existing);
            db.SaveChanges();
            return FakeImageEmbedder.UnitVectorAt(0);
        }
    }

    [Fact]
    public async Task Given_HiddenListing_When_Indexing_Then_IgnoresIt()
    {
        var (_, listing) = await SeedPublishedAsync();
        await SeedPhotoWithFileAsync(listing);
        await using (var scope = Factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CampusMarketDbContext>();
            var l = await db.Set<Listing>().SingleAsync(x => x.Id == listing.Id);
            l.Hide();
            await db.SaveChangesAsync();
        }

        var embedder = new FakeImageEmbedder();
        var indexed = await IndexOnceAsync(embedder);

        indexed.Should().Be(0);
        embedder.Calls.Should().Be(0);
    }

    [Fact]
    public async Task Given_PendingPhoto_When_StartingTheBackgroundService_Then_ItIndexesAndLogsIndexedCount()
    {
        // Seed one photo without an embedding in the shared DB BEFORE the service starts.
        var (_, listing) = await SeedPublishedAsync();
        await SeedPhotoWithFileAsync(listing);

        var fake = new FakeImageEmbedder();
        var logs = new CapturingLoggerProvider();
        await using var app = Factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureLogging(logging => logging.AddProvider(logs));
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IImageEmbedder>();
                services.AddSingleton<IImageEmbedder>(fake);
            });
        });

        // Starting a client starts the hosted services, which runs one pass at start.
        app.CreateClient();

        const string category = "CampusMarket.Api.Infrastructure.Background.ListingPhotoIndexService";
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (DateTime.UtcNow < deadline &&
               !logs.Entries.Any(e => e.Category == category && e.Message.StartsWith("Indexed ", StringComparison.Ordinal)))
            await Task.Delay(50);

        logs.Entries.Should().Contain(e => e.Category == category && e.Message.Contains("Indexed 1 photos", StringComparison.Ordinal));
        (await QueryDbAsync(db => db.Set<ListingPhotoEmbedding>().CountAsync())).Should().Be(1);
    }
}
