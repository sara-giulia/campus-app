using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using CampusMarket.Api.Common.Search;
using CampusMarket.Api.Domain.Blocks;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Domain.Translations;
using CampusMarket.Api.Features.Listings.SearchByPhoto;
using CampusMarket.Api.Infrastructure.Search;
using CampusMarket.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace CampusMarket.IntegrationTests.Listings;

public sealed class SearchByPhotoTests : IntegrationTestBase
{
    private const string Url = "/api/v1/listings/search/photo";
    private static readonly DateTimeOffset CreatedAt = new(2026, 10, 1, 9, 0, 0, TimeSpan.Zero);

    private static readonly byte[] PngImage = TestImages.Png(40, 30);
    private static readonly byte[] JpegImage = TestImages.Jpeg(40, 30);
    private static readonly byte[] GifImage = [0x47, 0x49, 0x46, 0x38, 0x39, 0x61, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00];

    private WebApplicationFactory<Program> WithFakeEmbedder(FakeImageEmbedder embedder) =>
        Factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IImageEmbedder>();
                services.AddSingleton<IImageEmbedder>(embedder);
            });
        });

    // Also wires a fake IClipTextEmbedder so the title lane runs the real PgClipTitleSearch against the test
    // Postgres: the fake supplies the ModelName filter and the vectors used to seed title rows. Replaces the
    // IClipTitleSearch binding (NoClipTitleSearch by default) with one built around the fake embedder.
    private WebApplicationFactory<Program> WithFakeEmbedders(FakeImageEmbedder image, FakeClipTextEmbedder text) =>
        Factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IImageEmbedder>();
                services.AddSingleton<IImageEmbedder>(image);
                services.RemoveAll<IClipTextEmbedder>();
                services.AddSingleton<IClipTextEmbedder>(text);
                services.RemoveAll<IClipTitleSearch>();
                services.AddScoped<IClipTitleSearch, PgClipTitleSearch>();
            });
        });

    private static HttpClient AnonymousClient(WebApplicationFactory<Program> app) => app.CreateClient();

    private static HttpClient AuthenticatedClient(WebApplicationFactory<Program> app, Guid memberId)
    {
        var client = app.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", TestTokens.Create(memberId));
        return client;
    }

    private static MultipartFormDataContent Form(byte[] content, string fileName, string contentType, string fieldName = "file")
    {
        var file = new ByteArrayContent(content);
        file.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        return new MultipartFormDataContent { { file, fieldName, fileName } };
    }

    private async Task<(Member Seller, Listing Listing)> SeedPublishedAsync(string title = "Manual POO", decimal price = 50m, string? description = null)
    {
        var seller = Member.Create(Guid.NewGuid().ToString("N")[..10], $"m{Guid.NewGuid():N}@student.ro", CreatedAt).Value;
        var listing = Listing.Create(new Listing.NewListing(seller.Id, title, Category.Textbook, Condition.Good, price, CreatedAt, description)).Value;
        listing.Publish(DateTimeOffset.UtcNow.AddDays(30).ToMicroseconds());
        await SeedAsync(seller, listing);
        return (seller, listing);
    }

    // Writes one ListingPhotoEmbedding row directly in the DB for a listing, using the given vector.
    private async Task SeedEmbeddingAsync(Listing listing, float[] vector, string model = FakeImageEmbedder.Name)
    {
        var photo = CampusMarket.Api.Domain.Photos.Photo.Create(
            listing,
            new CampusMarket.Api.Domain.Photos.ProcessedPhoto([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x01, 0x02, 0x03, 0x04], [0x05]),
            CreatedAt);
        await SeedAsync(photo);
        var embedding = ListingPhotoEmbedding.Create(photo.Id, listing.Id, vector, model, CreatedAt);
        await using var scope = Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CampusMarket.Api.Infrastructure.Persistence.CampusMarketDbContext>();
        db.Set<ListingPhotoEmbedding>().Add(embedding);
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task Given_NoImageEmbedder_When_SearchingByPhoto_Then_Returns503Unavailable()
    {
        // No fake embedder → NoImageEmbedder is registered by default.
        using var form = Form(PngImage, "photo.png", "image/png");

        var response = await Client.PostAsync(Url, form);

        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem!.Code.Should().Be("PhotoEmbedding.Unavailable");
    }

    [Fact]
    public async Task Given_EmptyForm_When_SearchingByPhoto_Then_Returns400Empty()
    {
        var fake = new FakeImageEmbedder();
        await using var app = WithFakeEmbedder(fake);
        // A form whose only part is in a different field than "file": IFormFile? file binds to null,
        // which the handler treats as Photo.Empty. An empty MultipartFormDataContent would instead
        // be rejected by ASP.NET's multipart reader with a ProblemDetails response.
        using var form = Form(PngImage, "photo.png", "image/png", fieldName: "other");

        var response = await AnonymousClient(app).PostAsync(Url, form);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem!.Code.Should().Be("Photo.Empty");
        fake.Calls.Should().Be(0);
    }

    [Fact]
    public async Task Given_GifImage_When_SearchingByPhoto_Then_Returns400InvalidFormat()
    {
        var fake = new FakeImageEmbedder();
        await using var app = WithFakeEmbedder(fake);
        using var form = Form(GifImage, "photo.png", "image/png");

        var response = await AnonymousClient(app).PostAsync(Url, form);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem!.Code.Should().Be("Photo.InvalidFormat");
        fake.Calls.Should().Be(0);
    }

    [Fact]
    public async Task Given_PngWithNoMatchingEmbedding_When_SearchingByPhoto_Then_Returns200Empty()
    {
        var fake = new FakeImageEmbedder();
        await using var app = WithFakeEmbedder(fake);
        using var form = Form(PngImage, "photo.png", "image/png");

        var response = await AnonymousClient(app).PostAsync(Url, form);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<SearchByPhotoResponse>(Json);
        body!.VisualMatches.Should().BeEmpty();
        body.TitleMatches.Should().BeEmpty();
        fake.Calls.Should().Be(1);
    }

    [Fact]
    public async Task Given_OneEmbeddedListing_When_SearchingByPhoto_Then_Returns200WithThatListing()
    {
        var (_, listing) = await SeedPublishedAsync("Laptop Dell");
        await SeedEmbeddingAsync(listing, FakeImageEmbedder.UnitVectorAt(0));

        var fake = new FakeImageEmbedder { Vector = FakeImageEmbedder.UnitVectorAt(0) };
        await using var app = WithFakeEmbedder(fake);
        using var form = Form(PngImage, "photo.png", "image/png");

        var response = await AnonymousClient(app).PostAsync(Url, form);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<SearchByPhotoResponse>(Json);
        body!.VisualMatches.Should().ContainSingle();
        body.VisualMatches[0].Id.Should().Be(listing.Id);
        body.VisualMatches[0].Similarity.Should().Be(1.0);
        body.VisualMatches[0].Title.Should().Be("Laptop Dell");
    }

    [Fact]
    public async Task Given_ListingOfSuspendedSeller_When_SearchingByPhoto_Then_FiltersItOut()
    {
        var (seller, listing) = await SeedPublishedAsync("Laptop");
        await SeedEmbeddingAsync(listing, FakeImageEmbedder.UnitVectorAt(0));
        seller.Suspend(Guid.NewGuid(), "spam", null, CreatedAt);
        await using var scope = Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CampusMarket.Api.Infrastructure.Persistence.CampusMarketDbContext>();
        db.Set<Member>().Update(seller);
        await db.SaveChangesAsync();

        var fake = new FakeImageEmbedder { Vector = FakeImageEmbedder.UnitVectorAt(0) };
        await using var app = WithFakeEmbedder(fake);
        using var form = Form(PngImage, "photo.png", "image/png");

        var response = await AnonymousClient(app).PostAsync(Url, form);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<SearchByPhotoResponse>(Json);
        body!.VisualMatches.Should().BeEmpty();
        body.TitleMatches.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_ListingOfBlockedSeller_When_LoggedViewerSearchesByPhoto_Then_FiltersItOut()
    {
        var (seller, listing) = await SeedPublishedAsync("Laptop");
        await SeedEmbeddingAsync(listing, FakeImageEmbedder.UnitVectorAt(0));
        var viewer = Member.Create("Ana", $"ana{Guid.NewGuid():N}@student.ro", CreatedAt).Value;
        var block = MemberBlock.Create(viewer.Id, seller.Id, CreatedAt).Value;
        await SeedAsync(viewer, block);

        var fake = new FakeImageEmbedder { Vector = FakeImageEmbedder.UnitVectorAt(0) };
        await using var app = WithFakeEmbedder(fake);
        using var form = Form(PngImage, "photo.png", "image/png");

        var response = await AuthenticatedClient(app, viewer.Id).PostAsync(Url, form);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<SearchByPhotoResponse>(Json);
        body!.VisualMatches.Should().BeEmpty();
        body.TitleMatches.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_EnglishLangAndFreshTranslation_When_SearchingByPhoto_Then_ReturnsTranslatedTitle()
    {
        var (_, listing) = await SeedPublishedAsync("Manual de algebra");
        await SeedEmbeddingAsync(listing, FakeImageEmbedder.UnitVectorAt(0));
        var translation = ListingTranslation.Create(
            listing.Id, "en", "Algebra book", null,
            "ro", ListingTranslation.HashOf(listing.Title, listing.Description), CreatedAt);
        await SeedAsync(translation);

        var fake = new FakeImageEmbedder { Vector = FakeImageEmbedder.UnitVectorAt(0) };
        await using var app = WithFakeEmbedder(fake);
        using var form = Form(PngImage, "photo.png", "image/png");

        var response = await AnonymousClient(app).PostAsync($"{Url}?lang=en", form);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<SearchByPhotoResponse>(Json);
        body!.VisualMatches.Should().ContainSingle();
        body.VisualMatches[0].Title.Should().Be("Algebra book");
    }

    [Fact]
    public async Task Given_EmbedderFails_When_SearchingByPhoto_Then_Returns400WithErrorCode()
    {
        var fake = new FakeImageEmbedder { FailWith = Error.Validation("Photo.ModelFailed", "model crashed") };
        await using var app = WithFakeEmbedder(fake);
        using var form = Form(PngImage, "photo.png", "image/png");

        var response = await AnonymousClient(app).PostAsync(Url, form);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem!.Code.Should().Be("Photo.ModelFailed");
        fake.Calls.Should().Be(1);
    }

    [Fact]
    public async Task Given_HiddenListing_When_Searching_Then_FilteredOutBySqlAndReturnsEmpty()
    {
        var (_, listing) = await SeedPublishedAsync();
        await SeedEmbeddingAsync(listing, FakeImageEmbedder.UnitVectorAt(0));
        // Hide the listing: the SQL join in PgPhotoSemanticSearch filters by Active status.
        await using (var scope = Factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CampusMarket.Api.Infrastructure.Persistence.CampusMarketDbContext>();
            var l = await db.Set<Listing>().SingleAsync(x => x.Id == listing.Id);
            l.Hide();
            await db.SaveChangesAsync();
        }

        var fake = new FakeImageEmbedder { Vector = FakeImageEmbedder.UnitVectorAt(0) };
        await using var app = WithFakeEmbedder(fake);
        using var form = Form(PngImage, "photo.png", "image/png");

        var response = await AnonymousClient(app).PostAsync(Url, form);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<SearchByPhotoResponse>(Json);
        body!.VisualMatches.Should().BeEmpty();
        body.TitleMatches.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_JpegImage_When_SearchingByPhoto_Then_Returns200OkEvenWithoutMatches()
    {
        var fake = new FakeImageEmbedder();
        await using var app = WithFakeEmbedder(fake);
        using var form = Form(JpegImage, "photo.jpg", "image/jpeg");

        var response = await AnonymousClient(app).PostAsync(Url, form);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<SearchByPhotoResponse>(Json);
        body!.VisualMatches.Should().BeEmpty();
        body.TitleMatches.Should().BeEmpty();
        fake.Calls.Should().Be(1);
    }

    // Writes one ListingTitleEmbedding row for a listing with the given vector, mirroring SeedEmbeddingAsync.
    private async Task SeedTitleEmbeddingAsync(Listing listing, float[] vector, string model = FakeClipTextEmbedder.Name)
    {
        var embedding = ListingTitleEmbedding.Create(listing.Id, vector, model, "test-hash", CreatedAt);
        await using var scope = Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CampusMarket.Api.Infrastructure.Persistence.CampusMarketDbContext>();
        db.Set<ListingTitleEmbedding>().Add(embedding);
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task Given_ListingWithOnlyTitleEmbedding_When_SearchingByPhoto_Then_ReturnsItInTitleMatches()
    {
        var (_, listing) = await SeedPublishedAsync("Casti wireless");
        await SeedTitleEmbeddingAsync(listing, FakeImageEmbedder.UnitVectorAt(0));

        var image = new FakeImageEmbedder { Vector = FakeImageEmbedder.UnitVectorAt(0) };
        var text = new FakeClipTextEmbedder();
        await using var app = WithFakeEmbedders(image, text);
        using var form = Form(PngImage, "photo.png", "image/png");

        var response = await AnonymousClient(app).PostAsync(Url, form);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<SearchByPhotoResponse>(Json);
        body!.VisualMatches.Should().BeEmpty();
        body.TitleMatches.Should().ContainSingle();
        body.TitleMatches[0].Id.Should().Be(listing.Id);
        body.TitleMatches[0].Similarity.Should().Be(1.0);
        body.TitleMatches[0].Title.Should().Be("Casti wireless");
    }

    [Fact]
    public async Task Given_ListingWithBothEmbeddings_When_SearchingByPhoto_Then_AppearsOnlyInVisualMatches()
    {
        var (_, listing) = await SeedPublishedAsync("Casti wireless");
        await SeedEmbeddingAsync(listing, FakeImageEmbedder.UnitVectorAt(0));
        await SeedTitleEmbeddingAsync(listing, FakeImageEmbedder.UnitVectorAt(0));

        var image = new FakeImageEmbedder { Vector = FakeImageEmbedder.UnitVectorAt(0) };
        var text = new FakeClipTextEmbedder();
        await using var app = WithFakeEmbedders(image, text);
        using var form = Form(PngImage, "photo.png", "image/png");

        var response = await AnonymousClient(app).PostAsync(Url, form);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<SearchByPhotoResponse>(Json);
        body!.VisualMatches.Should().ContainSingle(x => x.Id == listing.Id);
        body.TitleMatches.Should().NotContain(x => x.Id == listing.Id);
    }

    [Fact]
    public async Task Given_FakeEmbedder_When_PhotoIsUploaded_Then_EfListingPhotoEmbeddingStoreInsertsRow()
    {
        var (seller, listing) = await SeedPublishedAsync();
        var fake = new FakeImageEmbedder();
        await using var app = WithFakeEmbedder(fake);
        var client = AuthenticatedClient(app, seller.Id);

        using var upload = Form(PngImage, "photo.png", "image/png");
        var uploaded = await client.PostAsync($"/api/v1/listings/{listing.Id}/photos", upload);
        uploaded.StatusCode.Should().Be(HttpStatusCode.Created);

        var rows = await QueryDbAsync(db => db.Set<ListingPhotoEmbedding>().AsNoTracking().ToListAsync());
        rows.Should().ContainSingle();
        rows[0].ListingId.Should().Be(listing.Id);
        rows[0].Model.Should().Be(FakeImageEmbedder.Name);
    }
}
