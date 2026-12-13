using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using CampusMarket.Api.Common.Categories;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Domain.Photos;
using CampusMarket.Api.Features.Listings.SuggestCategory;
using CampusMarket.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SkiaSharp;

namespace CampusMarket.IntegrationTests.Listings;

public sealed class SuggestPhotoCategoryTests : IntegrationTestBase
{
    private const string Url = "/api/v1/listings/category-suggestion/photo";
    private const long MaxSizeBytes = 10_485_760;

    private static readonly Guid SellerId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly DateTimeOffset CreatedAt = new(2026, 10, 1, 9, 0, 0, TimeSpan.Zero);

    // The fake answers by the colour of the centre pixel: red → Electronics 0.91, green → Notes 0.75, blue → LabEquipment 0.40.
    private static readonly byte[] RedJpeg = TestImages.Jpeg(64, 48, background: SKColors.Red);
    private static readonly byte[] GreenPng = TestImages.Png(64, 48, SKColors.Green);
    private static readonly byte[] BlueWebP = TestImages.WebP(64, 48, SKColors.Blue);
    // "GIF89a": a real image start, but not an accepted format.
    private static readonly byte[] GifImage = [0x47, 0x49, 0x46, 0x38, 0x39, 0x61, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00];
    // A JPEG start that cannot be decoded.
    private static readonly byte[] BrokenJpeg = [0xFF, 0xD8, 0xFF, .. "this is not a picture at all"u8];
    private static readonly Lazy<byte[]> TooManyPixelsPng = new(() => TestImages.Gray8Png(8000, 5001));
    private static readonly Lazy<byte[]> TooLargePng = new(() => TestImages.PaddedPng(MaxSizeBytes + 1));

    private static readonly string[] ResponseProperties = ["category", "confidence"];

    public static TheoryData<byte[], string, string, Category, double> ConfidentImages => new()
    {
        { RedJpeg, "photo.jpg", "image/jpeg", Category.Electronics, 0.91 },
        { GreenPng, "photo.png", "image/png", Category.Notes, 0.75 }
    };

    [Theory]
    [MemberData(nameof(ConfidentImages))]
    public async Task Given_ConfidentSuggestion_When_SuggestingFromPhoto_Then_Returns200WithCategory(
        byte[] image, string fileName, string contentType, Category expected, double confidence)
    {
        // Arrange
        var fake = new FakePhotoCategorySuggester();
        await using var app = WithFake(fake);
        var client = LoggedInClient(app);
        using var form = Form(image, fileName, contentType);

        // Act
        var response = await client.PostAsync(Url, form);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<SuggestCategoryResponse>(Json);
        body!.Category.Should().Be(expected);
        body.Confidence.Should().Be(confidence);
        fake.Calls.Should().Be(1);

        await AssertNothingSavedAsync();
    }

    [Fact]
    public async Task Given_BlueWebPBelowMinConfidence_When_SuggestingFromPhoto_Then_Returns200WithNullCategory()
    {
        // Arrange
        var fake = new FakePhotoCategorySuggester();
        await using var app = WithFake(fake);
        var client = LoggedInClient(app);
        using var form = Form(BlueWebP, "photo.webp", "image/webp");

        // Act
        var response = await client.PostAsync(Url, form);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<SuggestCategoryResponse>(Json);
        body!.Category.Should().BeNull();
        body.Confidence.Should().Be(0.40);

        await AssertNothingSavedAsync();
    }

    [Fact]
    public async Task Given_MinConfidence03_When_SuggestingFromBlueWebP_Then_Returns200WithLabEquipment()
    {
        // Arrange
        var fake = new FakePhotoCategorySuggester();
        await using var app = WithFake(fake, builder => builder.UseSetting("Ml:PhotoCategory:MinConfidence", "0.3"));
        var client = LoggedInClient(app);
        using var form = Form(BlueWebP, "photo.webp", "image/webp");

        // Act
        var response = await client.PostAsync(Url, form);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<SuggestCategoryResponse>(Json);
        body!.Category.Should().Be(Category.LabEquipment);
        body.Confidence.Should().Be(0.40);

        await AssertNothingSavedAsync();
    }

    [Fact]
    public async Task Given_RedJpeg_When_SuggestingFromPhoto_Then_JsonHasExactlyCategoryAsTextAndConfidence()
    {
        // Arrange
        await using var app = WithFake(new FakePhotoCategorySuggester());
        var client = LoggedInClient(app);
        using var form = Form(RedJpeg, "photo.jpg", "image/jpeg");

        // Act
        var response = await client.PostAsync(Url, form);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        json.RootElement.EnumerateObject().Select(p => p.Name).Should().Equal(ResponseProperties);
        json.RootElement.GetProperty("category").ValueKind.Should().Be(JsonValueKind.String);
        json.RootElement.GetProperty("category").GetString().Should().Be("Electronics");
        json.RootElement.GetProperty("confidence").ValueKind.Should().Be(JsonValueKind.Number);

        await AssertNothingSavedAsync();
    }

    [Fact]
    public async Task Given_ListingWithPhoto_When_SuggestingFromPhoto_Then_NoRowAndNoFileIsAdded()
    {
        // Arrange
        var seller = Member.Create("Ion Ionescu", "ion@student.ro", CreatedAt).Value;
        var listing = Listing.Create(new Listing.NewListing(seller.Id, "Manual POO", Category.Textbook, Condition.Good, 50m, CreatedAt)).Value;
        await SeedAsync(seller, listing);
        await using var app = WithFake(new FakePhotoCategorySuggester());
        var client = LoggedInClient(app, seller.Id);
        using (var upload = Form(TestImages.Png(40, 30), "photo.png", "image/png"))
        {
            var uploaded = await client.PostAsync($"/api/v1/listings/{listing.Id}/photos", upload);
            uploaded.StatusCode.Should().Be(HttpStatusCode.Created);
        }

        var rowsBefore = await QueryDbAsync(db => db.Set<Photo>().CountAsync());
        var filesBefore = FilesOnDisk();
        using var form = Form(GreenPng, "photo.png", "image/png");

        // Act
        var response = await client.PostAsync(Url, form);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<SuggestCategoryResponse>(Json);
        body!.Category.Should().Be(Category.Notes);

        var rowsAfter = await QueryDbAsync(db => db.Set<Photo>().CountAsync());
        rowsAfter.Should().Be(rowsBefore);
        rowsAfter.Should().Be(1);
        FilesOnDisk().Should().BeEquivalentTo(filesBefore);
    }

    [Fact]
    public async Task Given_NoFileField_When_SuggestingFromPhoto_Then_Returns400EmptyAndSuggesterNotCalled()
    {
        // Arrange
        var fake = new FakePhotoCategorySuggester();
        await using var app = WithFake(fake);
        var client = LoggedInClient(app);
        using var form = Form(GreenPng, "photo.png", "image/png", fieldName: "image");

        // Act
        var response = await client.PostAsync(Url, form);

        // Assert
        await AssertErrorAsync(response, "Photo.Empty");
        fake.Calls.Should().Be(0);

        await AssertNothingSavedAsync();
    }

    [Fact]
    public async Task Given_FileOverTenMegabytes_When_SuggestingFromPhoto_Then_Returns400TooLargeAndSuggesterNotCalled()
    {
        // Arrange
        var fake = new FakePhotoCategorySuggester();
        await using var app = WithFake(fake);
        var client = LoggedInClient(app);
        using var form = Form(TooLargePng.Value, "big.png", "image/png");

        // Act
        var response = await client.PostAsync(Url, form);

        // Assert
        await AssertErrorAsync(response, "Photo.TooLarge");
        fake.Calls.Should().Be(0);

        await AssertNothingSavedAsync();
    }

    [Fact]
    public async Task Given_GifSentAsPng_When_SuggestingFromPhoto_Then_Returns400InvalidFormatAndSuggesterNotCalled()
    {
        // Arrange
        var fake = new FakePhotoCategorySuggester();
        await using var app = WithFake(fake);
        var client = LoggedInClient(app);
        using var form = Form(GifImage, "a.png", "image/png");

        // Act
        var response = await client.PostAsync(Url, form);

        // Assert
        await AssertErrorAsync(response, "Photo.InvalidFormat");
        fake.Calls.Should().Be(0);

        await AssertNothingSavedAsync();
    }

    [Fact]
    public async Task Given_JpegStartFollowedByGarbage_When_SuggestingFromPhoto_Then_Returns400InvalidFormat()
    {
        // Arrange
        var fake = new FakePhotoCategorySuggester();
        await using var app = WithFake(fake);
        var client = LoggedInClient(app);
        using var form = Form(BrokenJpeg, "broken.jpg", "image/jpeg");

        // Act
        var response = await client.PostAsync(Url, form);

        // Assert
        await AssertErrorAsync(response, "Photo.InvalidFormat");
        fake.Calls.Should().Be(1);

        await AssertNothingSavedAsync();
    }

    [Fact]
    public async Task Given_PngOverFortyMegapixels_When_SuggestingFromPhoto_Then_Returns400TooManyPixels()
    {
        // Arrange
        var fake = new FakePhotoCategorySuggester();
        await using var app = WithFake(fake);
        var client = LoggedInClient(app);
        using var form = Form(TooManyPixelsPng.Value, "huge.png", "image/png");

        // Act
        var response = await client.PostAsync(Url, form);

        // Assert
        await AssertErrorAsync(response, "Photo.TooManyPixels");
        fake.Calls.Should().Be(1);

        await AssertNothingSavedAsync();
    }

    [Fact]
    public async Task Given_NoToken_When_SuggestingFromPhoto_Then_Returns401ProblemDetails()
    {
        // Arrange
        var fake = new FakePhotoCategorySuggester();
        await using var app = WithFake(fake);
        var client = app.CreateClient();
        using var form = Form(RedJpeg, "photo.jpg", "image/jpeg");

        // Act
        var response = await client.PostAsync(Url, form);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");

        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem!.Status.Should().Be(401);
        problem.Code.Should().Be("Auth.Unauthorized");
        problem.Instance.Should().Be(Url);
        problem.TraceId.Should().NotBeEmpty();
        fake.Calls.Should().Be(0);

        await AssertNothingSavedAsync();
    }

    [Fact]
    public async Task Given_JsonBodyInsteadOfForm_When_SuggestingFromPhoto_Then_Returns415()
    {
        // Arrange
        var fake = new FakePhotoCategorySuggester();
        await using var app = WithFake(fake);
        var client = LoggedInClient(app);

        // Act
        var response = await client.PostAsJsonAsync(Url, new { file = "photo.png" }, Json);

        // Assert
        // The 415 is written by ASP.NET; only its status is asserted.
        response.StatusCode.Should().Be(HttpStatusCode.UnsupportedMediaType);
        fake.Calls.Should().Be(0);

        await AssertNothingSavedAsync();
    }

    [Fact]
    public async Task Given_PhotoModelDisabled_When_SuggestingFromPhoto_Then_Returns503Unavailable()
    {
        // Arrange
        AuthenticateAs(SellerId);
        using var form = Form(RedJpeg, "photo.jpg", "image/jpeg");

        // Act
        var response = await Client.PostAsync(Url, form);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);

        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem!.Code.Should().Be("PhotoCategory.Unavailable");
        problem.Detail.Should().Be("The category cannot be suggested from a photo right now.");
        await AssertNothingSavedAsync();
    }

    [PhotoModelFact]
    public async Task Given_RealModel_When_SuggestingFromLaptopPhoto_Then_Returns200Electronics()
    {
        // Arrange
        await using var app = WithRealModel();
        var client = LoggedInClient(app);
        using var form = Form(await File.ReadAllBytesAsync(DataPhoto("electronics-laptop-computer-1.jpg")), "laptop.jpg", "image/jpeg");

        // Act
        var response = await client.PostAsync(Url, form);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<SuggestCategoryResponse>(Json);
        body!.Category.Should().Be(Category.Electronics);
        body.Confidence.Should().BeInRange(0.6, 1.0);

        await AssertNothingSavedAsync();
    }

    [PhotoModelFact]
    public async Task Given_RealModel_When_SuggestingFromKettlePhoto_Then_Returns200Other()
    {
        // Arrange
        await using var app = WithRealModel();
        var client = LoggedInClient(app);
        using var form = Form(await File.ReadAllBytesAsync(DataPhoto("other-electric-kettle-1.jpg")), "kettle.jpg", "image/jpeg");

        // Act
        var response = await client.PostAsync(Url, form);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<SuggestCategoryResponse>(Json);
        body!.Category.Should().Be(Category.Other);
        body.Confidence.Should().BeInRange(0.0, 1.0);

        await AssertNothingSavedAsync();
    }

    [PhotoModelFact]
    public async Task Given_RealModel_When_SuggestingFromJpegStartFollowedByGarbage_Then_Returns400InvalidFormat()
    {
        // Arrange
        await using var app = WithRealModel();
        var client = LoggedInClient(app);
        using var form = Form(BrokenJpeg, "broken.jpg", "image/jpeg");

        // Act
        var response = await client.PostAsync(Url, form);

        // Assert
        await AssertErrorAsync(response, "Photo.InvalidFormat");

        await AssertNothingSavedAsync();
    }

    [PhotoModelFact]
    public async Task Given_RealModel_When_SuggestingFromPngOverFortyMegapixels_Then_Returns400TooManyPixels()
    {
        // Arrange
        await using var app = WithRealModel();
        var client = LoggedInClient(app);
        using var form = Form(TooManyPixelsPng.Value, "huge.png", "image/png");

        // Act
        var response = await client.PostAsync(Url, form);

        // Assert
        await AssertErrorAsync(response, "Photo.TooManyPixels");

        await AssertNothingSavedAsync();
    }

    // A copy of the API on the same database with the fake instead of CLIP (same lifetime: singleton).
    private WebApplicationFactory<Program> WithFake(FakePhotoCategorySuggester fake, Action<IWebHostBuilder>? configure = null) =>
        Factory.WithWebHostBuilder(builder =>
        {
            configure?.Invoke(builder);
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IPhotoCategorySuggester>();
                services.AddSingleton<IPhotoCategorySuggester>(fake);
            });
        });

    // A copy that loads the real CLIP model from the test output (ml-models/photo-category).
    private WebApplicationFactory<Program> WithRealModel() =>
        Factory.WithWebHostBuilder(builder => builder.UseSetting("Ml:PhotoCategory:Enabled", "true"));

    // AuthenticateAs sets the header of the base Client only, so a copy's client gets its own.
    private static HttpClient LoggedInClient(WebApplicationFactory<Program> app, Guid? memberId = null)
    {
        var client = app.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", TestTokens.Create(memberId ?? SellerId));
        return client;
    }

    private static MultipartFormDataContent Form(byte[] content, string fileName, string contentType, string fieldName = "file")
    {
        var file = new ByteArrayContent(content);
        file.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        return new MultipartFormDataContent { { file, fieldName, fileName } };
    }

    // ml/data/photos of the repository: the root is the first folder above the test output that has ml/.
    private static string DataPhoto(string fileName)
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (!Directory.Exists(Path.Combine(directory.FullName, "ml")))
            directory = directory.Parent ?? throw new DirectoryNotFoundException("The repository root (with ml/) was not found.");

        return Path.Combine(directory.FullName, "ml", "data", "photos", fileName);
    }

    private static async Task AssertErrorAsync(HttpResponseMessage response, string code)
    {
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem!.Code.Should().Be(code);
    }

    private string[] FilesOnDisk() =>
        Directory.Exists(Factory.PhotosPath)
            ? Directory.GetFiles(Factory.PhotosPath, "*", SearchOption.AllDirectories)
            : [];

    private async Task AssertNothingSavedAsync()
    {
        var photos = await QueryDbAsync(db => db.Set<Photo>().CountAsync());
        photos.Should().Be(0);
        var listings = await QueryDbAsync(db => db.Set<Listing>().CountAsync());
        listings.Should().Be(0);
        FilesOnDisk().Should().BeEmpty();
    }
}

