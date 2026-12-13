using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using CampusMarket.Api.Common.Images;
using CampusMarket.Api.Common.Storage;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Domain.Photos;
using CampusMarket.Api.Domain.Reports;
using CampusMarket.Api.Features.Photos;
using CampusMarket.Api.Features.Photos.GenerateListingImage;
using CampusMarket.Api.Features.Photos.GetListingPhotos;
using CampusMarket.Api.Infrastructure.Images;
using CampusMarket.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using static CampusMarket.IntegrationTests.Infrastructure.TestHelpers;

namespace CampusMarket.IntegrationTests.Photos;

// The Cloudflare provider (FLUX image model and a Llama for the subject), always answered by a fake handler:
// no test calls the real Cloudflare or any network address.
public sealed class AiIllustrationTests : IntegrationTestBase
{
    private static readonly DateTimeOffset CreatedAt = new(2026, 10, 1, 9, 0, 0, TimeSpan.Zero);

    private const string BaseUrl = "http://cloudflare.test/";
    private const string AccountId = "acc-test";
    private const string ApiToken = "token-test";
    private const string Flux = "flux";
    private const string Llama = "llama";
    private const string ImagePath = "/accounts/acc-test/ai/run/@cf/black-forest-labs/flux-1-schnell";
    private const string TextPath = "/accounts/acc-test/ai/run/@cf/meta/llama-3.1-8b-instruct";

    private static readonly string ServiceCategory = typeof(ImageGenerationService).FullName!;
    private const string ImageGeneratorCategory = "CampusMarket.Api.Infrastructure.Images.CloudflareImageGenerator";
    private const string PromptWriterCategory = "CampusMarket.Api.Infrastructure.Images.CloudflarePromptWriter";
    private const string MissingKeyCategory = "CampusMarket.Api.Infrastructure.Images.MissingCloudflareKeyWarning";

    private const string WebPContentType = "image/webp";
    private const string SvgContentType = "image/svg+xml";
    private const string BikeTitle = "Bicicleta MTB rosie";
    private const string LlmSubject = "a red bike";
    private const string WordListSubject = "a red mountain bike";

    private const string SpamTitle = "BANI RAPIZI, SUNA ACUM!!!";
    private const string SpamDescription = "Metoda sigura de castig online!!! Suna la 0739 465 387.";

    private const string ContactDescription = "Sunati la 0722 123 456 sau ana.pop@gmail.com, www.olx.ro/x";

    // Only an upper bound: the wait ends as soon as the service logs the listing. A busy CI runner can need more than 5 s.
    private static readonly TimeSpan Expected = TimeSpan.FromSeconds(30);

    // A real JPEG large enough for the thumbnail (at most 400 px) to be a different file from the image.
    private static readonly byte[] ModelJpeg = TestImages.Jpeg(800, 600);

    // Starts like a JPEG, so PhotoFormat.Detect accepts it, but Skia cannot decode it.
    private static readonly byte[] BrokenJpeg = [0xFF, 0xD8, 0xFF, 0x00, 0x11, 0x22, 0x33, 0x44, 0x55, 0x66, 0x77];

    // A small real PNG (1x1), the same file the Postman collection uploads.
    private static readonly byte[] ListingPhoto = File.ReadAllBytes(FindRepoFile("postman", "files", "listing-photo.png"));

    private readonly CapturingLoggerProvider _logs = new();

    // A copy of the API on the same database with image generation on, the given settings and the capturing logger.
    private WebApplicationFactory<Program> WithSettings(
        Dictionary<string, string> settings, Action<IServiceCollection>? configureServices = null) =>
        Factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ImageGeneration:Enabled", "true");
            foreach (var (key, value) in settings)
                builder.UseSetting(key, value);
            builder.ConfigureLogging(logging => logging
                .AddProvider(_logs)
                .AddFilter<CapturingLoggerProvider>(ServiceCategory, LogLevel.Debug));
            if (configureServices is not null)
                builder.ConfigureTestServices(configureServices);
        });

    private static Dictionary<string, string> CloudflareSettings(bool useTextModel = true, int? dailyLimit = null)
    {
        var settings = new Dictionary<string, string>
        {
            ["ImageGeneration:Provider"] = ImageGenerationOptions.CloudflareProvider,
            ["ImageGeneration:Cloudflare:BaseUrl"] = BaseUrl,
            ["ImageGeneration:Cloudflare:AccountId"] = AccountId,
            ["ImageGeneration:Cloudflare:ApiToken"] = ApiToken,
            ["ImageGeneration:Cloudflare:UseTextModel"] = useTextModel ? "true" : "false"
        };
        if (dailyLimit is not null)
            settings["ImageGeneration:DailyLimit"] = dailyLimit.Value.ToString(System.Globalization.CultureInfo.InvariantCulture);
        return settings;
    }

    // Cloudflare as the provider, with both HttpClients answered by the fake handler. The prompt writer client is
    // replaced only when the app registers it (UseTextModel), otherwise the app keeps its SimplePromptWriter.
    private WebApplicationFactory<Program> WithCloudflare(
        FakeCloudflareHandler fake, bool useTextModel = true, int? dailyLimit = null, TimeProvider? clock = null) =>
        WithSettings(CloudflareSettings(useTextModel, dailyLimit), services =>
        {
            services.AddHttpClient<IImageGenerator, CloudflareImageGenerator>()
                .ConfigurePrimaryHttpMessageHandler(() => fake);
            if (useTextModel)
                services.AddHttpClient<IIllustrationPromptWriter, CloudflarePromptWriter>()
                    .ConfigurePrimaryHttpMessageHandler(() => fake);
            if (clock is not null)
            {
                services.RemoveAll<TimeProvider>();
                services.AddSingleton(clock);
            }
        });

    // Waits for the service's own log line about the listing (generated, skipped or failed), never on the database.
    private Task<bool> WaitForServiceAsync(Guid listingId) =>
        WaitUntilAsync(() => ServiceLogsAbout(listingId).Count > 0, Expected);

    private List<CapturingLoggerProvider.Entry> ServiceLogsAbout(Guid listingId) =>
        _logs.Entries.Where(e => e.Category == ServiceCategory && e.Message.Contains(listingId.ToString())).ToList();

    private List<CapturingLoggerProvider.Entry> Logs(string category, LogLevel level) =>
        _logs.Entries.Where(e => e.Category == category && e.Level == level).ToList();

    private Task<List<Photo>> PhotosOfAsync(Guid listingId) =>
        QueryDbAsync(db => db.Set<Photo>().AsNoTracking().Where(p => p.ListingId == listingId).ToListAsync());

    private string PhotoPath(Guid listingId, string fileName) =>
        Path.Combine(Factory.PhotosPath, listingId.ToString(), fileName);

    private static Member NewSeller() => Member.Create("Ion Ionescu", "ion@student.ro", CreatedAt).Value;

    private static Listing NewListing(
        Member seller, string title = BikeTitle, string? description = null, bool published = false,
        Category category = Category.Other)
    {
        var listing = Listing.Create(new Listing.NewListing(seller.Id, title, category, Condition.Good, 300m, CreatedAt, description)).Value;
        if (published)
            listing.Publish(DateTimeOffset.UtcNow.AddDays(30).ToMicroseconds());
        return listing;
    }

    // Publishes the listing with the copy's client and waits until the service is done with it.
    private async Task PublishAndWaitAsync(WebApplicationFactory<Program> app, Member seller, Listing listing)
    {
        using var client = LoggedInClient(app, seller.Id);
        var response = await client.PostAsync($"/api/v1/listings/{listing.Id}/publish", null);
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await WaitForServiceAsync(listing.Id)).Should().BeTrue("the service must handle the listing within 30 seconds");
    }

    // Starts the copy (the service queues the Active listings at start) and waits for the listing.
    private async Task StartAndWaitAsync(WebApplicationFactory<Program> app, Listing listing)
    {
        app.CreateClient().Dispose();
        (await WaitForServiceAsync(listing.Id)).Should().BeTrue("the service must handle the listing within 30 seconds");
    }

    private static string ExpectedPrompt(string subject) =>
        $"simple flat cartoon illustration of {subject}, plain light background, soft colors, centered, no text, no letters, no logos, no watermark";

    private static string FluxPrompt(FakeCloudflareHandler fake)
    {
        using var json = JsonDocument.Parse(fake.RequestsTo(Flux).Single().Body);
        return json.RootElement.GetProperty("prompt").GetString()!;
    }

    // A model image seeded as Active with its photo already there, as a previous run of the service left it.
    private async Task SeedModelImageAsync(Member seller, DateTimeOffset createdAt)
    {
        var listing = NewListing(seller, "Manual POO", published: true, category: Category.Textbook);
        var photo = Photo.CreateGenerated(listing, 0, new ProcessedPhoto([1], [1]), createdAt).Value;
        await SeedAsync(listing, photo);
    }

    // A clock pinned to 12:00 UTC of today (plus the seconds the test takes), so "today" and "yesterday" never
    // depend on how close to midnight the test runs.
    private static AdjustableTimeProvider NoonClock(out DateTimeOffset startOfToday)
    {
        var now = DateTimeOffset.UtcNow;
        startOfToday = DailyImageLimit.StartOfDay(now);
        var clock = new AdjustableTimeProvider();
        clock.Advance(startOfToday.AddHours(12) - now);
        return clock;
    }

    private static Exception? Failure(string? failure) => failure switch
    {
        "connection" => new HttpRequestException("No route to host."),
        "timeout" => new TaskCanceledException("The request timed out."),
        _ => null
    };

    [Fact]
    public async Task Given_CleanDraft_When_Publishing_Then_ListingGetsWebPIllustrationFromCloudflare()
    {
        // Arrange
        var seller = NewSeller();
        var listing = NewListing(seller);
        await SeedAsync(seller, listing);
        var fake = new FakeCloudflareHandler();
        await using var app = WithCloudflare(fake);
        using var client = LoggedInClient(app, seller.Id);

        // Act
        var response = await client.PostAsync($"/api/v1/listings/{listing.Id}/publish", null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await response.Content.ReadAsStringAsync()).Should().BeEmpty();
        (await WaitForServiceAsync(listing.Id)).Should().BeTrue("the service must handle the listing within 30 seconds");

        var photo = (await PhotosOfAsync(listing.Id)).Single();
        photo.ContentType.Should().Be(WebPContentType);
        photo.IsGenerated.Should().BeTrue();
        photo.ThumbnailFileName.Should().Be($"{photo.Id}.thumb.webp");
        File.Exists(PhotoPath(listing.Id, photo.FileName)).Should().BeTrue();
        File.Exists(PhotoPath(listing.Id, photo.ThumbnailFileName!)).Should().BeTrue();

        var list = await Client.GetFromJsonAsync<GetListingPhotosResponse>($"/api/v1/listings/{listing.Id}/photos", Json);
        var item = list!.Items.Should().ContainSingle().Subject;
        item.IsGenerated.Should().BeTrue();
        item.ThumbnailUrl.Should().EndWith("/thumbnail");

        var image = await Client.GetAsync($"/api/v1/photos/{photo.Id}");
        image.StatusCode.Should().Be(HttpStatusCode.OK);
        image.Content.Headers.ContentType!.MediaType.Should().Be(WebPContentType);
        var thumbnail = await Client.GetAsync($"/api/v1/photos/{photo.Id}/thumbnail");
        thumbnail.StatusCode.Should().Be(HttpStatusCode.OK);
        thumbnail.Content.Headers.ContentType!.MediaType.Should().Be(WebPContentType);
        var imageBytes = await image.Content.ReadAsByteArrayAsync();
        var thumbnailBytes = await thumbnail.Content.ReadAsByteArrayAsync();
        TestImages.IsWebP(imageBytes).Should().BeTrue();
        TestImages.IsWebP(thumbnailBytes).Should().BeTrue();
        thumbnailBytes.Should().NotEqual(imageBytes);

        fake.Calls(Llama).Should().Be(1);
        fake.Calls(Flux).Should().Be(1);
        fake.Requests.Should().OnlyContain(r =>
            r.Authorization == $"Bearer {ApiToken}" && r.ContentLength > 0 && !r.Chunked
            && r.Path.StartsWith("/accounts/acc-test/ai/run/"));
        fake.RequestsTo(Llama).Single().Path.Should().Be(TextPath);
        fake.RequestsTo(Flux).Single().Path.Should().Be(ImagePath);

        using var text = JsonDocument.Parse(fake.RequestsTo(Llama).Single().Body);
        text.RootElement.GetProperty("max_tokens").GetInt32().Should().Be(30);
        var messages = text.RootElement.GetProperty("messages");
        messages[0].GetProperty("role").GetString().Should().Be("system");
        messages[1].GetProperty("role").GetString().Should().Be("user");
        messages[1].GetProperty("content").GetString().Should().Be($"Title: {BikeTitle}\nDescription: ");

        using var flux = JsonDocument.Parse(fake.RequestsTo(Flux).Single().Body);
        flux.RootElement.GetProperty("prompt").GetString().Should().Be(ExpectedPrompt(LlmSubject));
        flux.RootElement.GetProperty("steps").GetInt32().Should().Be(4);

        Logs(PromptWriterCategory, LogLevel.Warning).Should().BeEmpty();
        Logs(ImageGeneratorCategory, LogLevel.Warning).Should().BeEmpty();
    }

    [Fact]
    public async Task Given_DescriptionWithContactData_When_Publishing_Then_LlmRequestHasNoPersonalData()
    {
        // Arrange
        var seller = NewSeller();
        // Publishing this text is flagged by the spam rules (phone, link), and a flagged listing never gets an
        // image, so the listing is seeded Active without a report (an Admin dismissed it, or it was published
        // before the rules) and the service picks it up at start.
        var listing = NewListing(seller, description: ContactDescription, published: true);
        await SeedAsync(seller, listing);
        var fake = new FakeCloudflareHandler();
        await using var app = WithCloudflare(fake);

        // Act
        await StartAndWaitAsync(app, listing);

        // Assert
        var body = fake.RequestsTo(Llama).Single().Body;
        body.Should().Contain("Sunati la").And.NotContain("0722").And.NotContain("ana.pop").And.NotContain("olx");
        (await PhotosOfAsync(listing.Id)).Should().ContainSingle().Which.ContentType.Should().Be(WebPContentType);
    }

    [Fact]
    public async Task Given_LongDescription_When_GeneratingIllustration_Then_LlmGetsFirst300Characters()
    {
        // Arrange
        var seller = NewSeller();
        var description = string.Concat(Enumerable.Repeat("Roti noi si frane bune. ", 20)).Trim();
        var listing = NewListing(seller, description: description, published: true);
        await SeedAsync(seller, listing);
        var fake = new FakeCloudflareHandler();
        await using var app = WithCloudflare(fake);

        // Act
        await StartAndWaitAsync(app, listing);

        // Assert
        using var text = JsonDocument.Parse(fake.RequestsTo(Llama).Single().Body);
        text.RootElement.GetProperty("messages")[1].GetProperty("content").GetString()
            .Should().Be($"Title: {BikeTitle}\nDescription: {description[..300]}");
        (await PhotosOfAsync(listing.Id)).Should().ContainSingle().Which.ContentType.Should().Be(WebPContentType);
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError, "{}", null)]
    [InlineData(HttpStatusCode.OK, "{}", "connection")]
    [InlineData(HttpStatusCode.OK, "{}", "timeout")]
    [InlineData(HttpStatusCode.OK, "not json", null)]
    [InlineData(HttpStatusCode.OK, """{"result":{"response":"o bicicletă roșie"}}""", null)]
    [InlineData(HttpStatusCode.OK, """{"result":{"response":{"text":"x"}}}""", null)]
    [InlineData(HttpStatusCode.OK, """{"result":{"response":"Sorry, I cannot help with that"}}""", null)]
    [InlineData(HttpStatusCode.OK, """{"result":{"response":"a bike from 2024"}}""", null)]
    [InlineData(HttpStatusCode.OK, "{}", null)]
    [InlineData(HttpStatusCode.OK, "null", null)]
    public async Task Given_LlmFails_When_Publishing_Then_WordListSubjectIsUsedAndWarningLogged(
        HttpStatusCode status, string body, string? failure)
    {
        // Arrange
        var seller = NewSeller();
        var listing = NewListing(seller);
        await SeedAsync(seller, listing);
        var fake = new FakeCloudflareHandler { Text = new Reply(status, body, Failure(failure)) };
        await using var app = WithCloudflare(fake);

        // Act
        await PublishAndWaitAsync(app, seller, listing);

        // Assert
        FluxPrompt(fake).Should().Be(ExpectedPrompt(WordListSubject));
        var photo = (await PhotosOfAsync(listing.Id)).Single();
        photo.ContentType.Should().Be(WebPContentType);
        photo.IsGenerated.Should().BeTrue();
        fake.Calls(Llama).Should().Be(1);
        Logs(PromptWriterCategory, LogLevel.Warning).Should().ContainSingle()
            .Which.Message.Should().StartWith("The LLM").And.EndWith("using the word list");
    }

    [Fact]
    public async Task Given_TextModelOff_When_Publishing_Then_NoLlmCallAndWordListPrompt()
    {
        // Arrange
        var seller = NewSeller();
        var listing = NewListing(seller);
        await SeedAsync(seller, listing);
        var fake = new FakeCloudflareHandler();
        await using var app = WithCloudflare(fake, useTextModel: false);

        // Act
        await PublishAndWaitAsync(app, seller, listing);

        // Assert
        fake.Calls(Llama).Should().Be(0);
        fake.Calls(Flux).Should().Be(1);
        FluxPrompt(fake).Should().Be(ExpectedPrompt(WordListSubject));
        (await PhotosOfAsync(listing.Id)).Should().ContainSingle().Which.ContentType.Should().Be(WebPContentType);
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError, "{}", null)]
    [InlineData(HttpStatusCode.TooManyRequests, "{}", null)]
    [InlineData(HttpStatusCode.OK, "not json", null)]
    [InlineData(HttpStatusCode.OK, """{"result":{"image":"not base64"}}""", null)]
    [InlineData(HttpStatusCode.OK, """{"result":{"image":"aGVsbG8gd29ybGQ="}}""", null)]
    [InlineData(HttpStatusCode.OK, "{}", null)]
    [InlineData(HttpStatusCode.OK, """{"result":null}""", null)]
    [InlineData(HttpStatusCode.OK, "null", null)]
    [InlineData(HttpStatusCode.OK, """{"result":{}}""", null)]
    [InlineData(HttpStatusCode.OK, "{}", "timeout")]
    [InlineData(HttpStatusCode.OK, "{}", "connection")]
    public async Task Given_ImageModelFails_When_Publishing_Then_SvgIsUsedAndWarningLogged(
        HttpStatusCode status, string body, string? failure)
    {
        // Arrange
        var seller = NewSeller();
        var listing = NewListing(seller);
        await SeedAsync(seller, listing);
        var fake = new FakeCloudflareHandler { Image = new Reply(status, body, Failure(failure)) };
        await using var app = WithCloudflare(fake);

        // Act
        await PublishAndWaitAsync(app, seller, listing);

        // Assert
        var photo = (await PhotosOfAsync(listing.Id)).Single();
        photo.ContentType.Should().Be(SvgContentType);
        photo.IsGenerated.Should().BeTrue();
        photo.ThumbnailFileName.Should().BeNull();
        fake.Calls(Flux).Should().Be(1);
        Logs(ImageGeneratorCategory, LogLevel.Warning).Should().ContainSingle()
            .Which.Message.Should().EndWith("using the SVG");
    }

    [Fact]
    public async Task Given_ImageThatSkiaCannotDecode_When_Publishing_Then_SvgIsSaved()
    {
        // Arrange
        var seller = NewSeller();
        var listing = NewListing(seller);
        await SeedAsync(seller, listing);
        var fake = new FakeCloudflareHandler { Image = Reply.Image(BrokenJpeg) };
        await using var app = WithCloudflare(fake);

        // Act
        await PublishAndWaitAsync(app, seller, listing);

        // Assert
        var photo = (await PhotosOfAsync(listing.Id)).Single();
        photo.ContentType.Should().Be(SvgContentType);
        photo.ThumbnailFileName.Should().BeNull();
        (await File.ReadAllTextAsync(PhotoPath(listing.Id, photo.FileName))).Should().StartWith("<svg");
        fake.Calls(Flux).Should().Be(1);
        Logs(ImageGeneratorCategory, LogLevel.Warning).Should().BeEmpty();
    }

    [Fact]
    public async Task Given_CloudflareWithoutApiToken_When_Publishing_Then_SvgIsUsedWithoutAnyCallAndWarningOnce()
    {
        // Arrange
        var seller = NewSeller();
        var listing = NewListing(seller);
        await SeedAsync(seller, listing);
        var fake = new FakeCloudflareHandler();
        var settings = CloudflareSettings();
        settings["ImageGeneration:Cloudflare:ApiToken"] = "";
        // Every HttpClient of the app would reach the fake, so the test sees that none is used.
        await using var app = WithSettings(settings, services =>
            services.ConfigureHttpClientDefaults(http => http.ConfigurePrimaryHttpMessageHandler(() => fake)));

        // Act
        await PublishAndWaitAsync(app, seller, listing);

        // Assert
        var photo = (await PhotosOfAsync(listing.Id)).Single();
        photo.ContentType.Should().Be(SvgContentType);
        photo.IsGenerated.Should().BeTrue();
        fake.Requests.Should().BeEmpty();
        app.Services.GetRequiredService<IImageGenerator>().Should().BeOfType<SvgImageGenerator>();
        Logs(MissingKeyCategory, LogLevel.Warning).Should().ContainSingle()
            .Which.Message.Should().StartWith("ImageGeneration:Provider is Cloudflare but");
    }

    // The app never registers the Cloudflare generator without an AccountId; the test does, to see the path it
    // builds then (an empty account segment) still goes only to the fake.
    [Fact]
    public async Task Given_CloudflareGeneratorWithoutAccountId_When_Publishing_Then_PathHasEmptyAccountSegment()
    {
        // Arrange
        var seller = NewSeller();
        var listing = NewListing(seller);
        await SeedAsync(seller, listing);
        var fake = new FakeCloudflareHandler();
        var settings = CloudflareSettings();
        settings.Remove("ImageGeneration:Cloudflare:AccountId");
        await using var app = WithSettings(settings, services =>
            services.AddHttpClient<IImageGenerator, CloudflareImageGenerator>(client => client.BaseAddress = new Uri(BaseUrl))
                .ConfigurePrimaryHttpMessageHandler(() => fake));

        // Act
        await PublishAndWaitAsync(app, seller, listing);

        // Assert
        fake.Requests.Should().ContainSingle()
            .Which.Path.Should().Be("/accounts//ai/run/@cf/black-forest-labs/flux-1-schnell");
        (await PhotosOfAsync(listing.Id)).Should().ContainSingle().Which.ContentType.Should().Be(WebPContentType);
    }

    [Fact]
    public async Task Given_SpamDraftAndCleanDraft_When_Publishing_Then_OnlyCleanListingGetsIllustration()
    {
        // Arrange
        var seller = NewSeller();
        var spam = NewListing(seller, SpamTitle, SpamDescription);
        var clean = NewListing(seller);
        await SeedAsync(seller, spam, clean);
        var fake = new FakeCloudflareHandler();
        await using var app = WithCloudflare(fake);
        using var client = LoggedInClient(app, seller.Id);
        var spamResponse = await client.PostAsync($"/api/v1/listings/{spam.Id}/publish", null);

        // Act
        var response = await client.PostAsync($"/api/v1/listings/{clean.Id}/publish", null);

        // Assert
        spamResponse.StatusCode.Should().Be(HttpStatusCode.NoContent);
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await WaitForServiceAsync(clean.Id)).Should().BeTrue("the service must handle the listing within 30 seconds");

        var report = await QueryDbAsync(db => db.Set<Report>().AsNoTracking().SingleAsync());
        report.ListingId.Should().Be(spam.Id);
        report.IsAutomatic.Should().BeTrue();
        (await PhotosOfAsync(spam.Id)).Should().BeEmpty();
        (await PhotosOfAsync(clean.Id)).Should().ContainSingle().Which.ContentType.Should().Be(WebPContentType);
        // The queue is read in order, so the spam listing would have been handled before the clean one.
        ServiceLogsAbout(spam.Id).Should().BeEmpty();
        fake.Calls(Llama).Should().Be(1);
        fake.Calls(Flux).Should().Be(1);
        fake.RequestsTo(Llama).Single().Body.Should().Contain(BikeTitle).And.NotContain("BANI");
    }

    [Fact]
    public async Task Given_ActiveListingWithPendingAutomaticReport_When_AppStarts_Then_ItGetsNoIllustration()
    {
        // Arrange
        var seller = NewSeller();
        var flagged = NewListing(seller, "Manual POO", published: true, category: Category.Textbook);
        var draft = NewListing(seller);
        await SeedAsync(seller, flagged, draft);
        await SeedAsync(Report.CreateAutomatic(flagged.Id, 0.9, CreatedAt));
        var fake = new FakeCloudflareHandler();
        await using var app = WithCloudflare(fake);
        app.CreateClient().Dispose();

        // Act
        // A draft published after the start is queued after every listing of the start, so once it is done
        // the flagged listing would have been handled too.
        await PublishAndWaitAsync(app, seller, draft);

        // Assert
        (await PhotosOfAsync(flagged.Id)).Should().BeEmpty();
        ServiceLogsAbout(flagged.Id).Should().BeEmpty();
        (await PhotosOfAsync(draft.Id)).Should().ContainSingle().Which.ContentType.Should().Be(WebPContentType);
        fake.Calls(Flux).Should().Be(1);
        fake.Calls(Llama).Should().Be(1);
        fake.RequestsTo(Llama).Single().Body.Should().Contain(BikeTitle).And.NotContain("Manual POO");
    }

    [Fact]
    public async Task Given_ActiveListingWithDismissedAutomaticReport_When_AppStarts_Then_ItGetsIllustration()
    {
        // Arrange
        var seller = NewSeller();
        var listing = NewListing(seller, published: true);
        await SeedAsync(seller, listing);
        var report = Report.CreateAutomatic(listing.Id, 0.9, CreatedAt);
        report.Dismiss(CreatedAt.AddHours(1));
        await SeedAsync(report);
        var fake = new FakeCloudflareHandler();
        await using var app = WithCloudflare(fake);

        // Act
        await StartAndWaitAsync(app, listing);

        // Assert
        var photo = (await PhotosOfAsync(listing.Id)).Single();
        photo.ContentType.Should().Be(WebPContentType);
        photo.IsGenerated.Should().BeTrue();
        fake.Calls(Flux).Should().Be(1);
    }

    // The demo seed and the listings from before the model have only the SVG; once a model is set they get its image.
    [Fact]
    public async Task Given_ActiveListingWithOnlyItsSvg_When_AppStartsWithCloudflare_Then_WebPReplacesTheSvg()
    {
        // Arrange
        var seller = NewSeller();
        var listing = NewListing(seller, published: true);
        var svg = Photo.CreateGenerated(listing, 0, "<svg/>"u8.ToArray(), PhotoFormat.Svg, CreatedAt).Value;
        await SeedAsync(seller, listing, svg);
        Directory.CreateDirectory(Path.GetDirectoryName(PhotoPath(listing.Id, svg.FileName))!);
        await File.WriteAllTextAsync(PhotoPath(listing.Id, svg.FileName), "<svg/>");
        var fake = new FakeCloudflareHandler();
        await using var app = WithCloudflare(fake);

        // Act
        await StartAndWaitAsync(app, listing);

        // Assert
        var photo = (await PhotosOfAsync(listing.Id)).Single();
        photo.Id.Should().NotBe(svg.Id);
        photo.ContentType.Should().Be(WebPContentType);
        photo.Position.Should().Be(0);
        File.Exists(PhotoPath(listing.Id, photo.FileName)).Should().BeTrue();
        File.Exists(PhotoPath(listing.Id, svg.FileName)).Should().BeFalse();
        fake.Calls(Flux).Should().Be(1);
    }

    // Real time: the three listings are made within seconds, so the day changes only if the test runs over midnight UTC.
    [Fact]
    public async Task Given_DailyLimitTwo_When_PublishingThreeDrafts_Then_ThirdGetsSvgWithoutCall()
    {
        // Arrange
        var seller = NewSeller();
        var first = NewListing(seller);
        var second = NewListing(seller);
        var third = NewListing(seller);
        await SeedAsync(seller, first, second, third);
        var fake = new FakeCloudflareHandler();
        await using var app = WithCloudflare(fake, dailyLimit: 2);
        await PublishAndWaitAsync(app, seller, first);
        await PublishAndWaitAsync(app, seller, second);

        // Act
        await PublishAndWaitAsync(app, seller, third);

        // Assert
        (await PhotosOfAsync(first.Id)).Should().ContainSingle().Which.ContentType.Should().Be(WebPContentType);
        (await PhotosOfAsync(second.Id)).Should().ContainSingle().Which.ContentType.Should().Be(WebPContentType);
        (await PhotosOfAsync(third.Id)).Should().ContainSingle().Which.ContentType.Should().Be(SvgContentType);
        fake.Calls(Flux).Should().Be(2);
        fake.Calls(Llama).Should().Be(2);
    }

    // Real time, as above.
    [Fact]
    public async Task Given_IllustrationReplacedByRealPhoto_When_PublishingAnother_Then_LimitIsNotGivenBack()
    {
        // Arrange
        var seller = NewSeller();
        var first = NewListing(seller);
        var second = NewListing(seller);
        await SeedAsync(seller, first, second);
        var fake = new FakeCloudflareHandler();
        await using var app = WithCloudflare(fake, dailyLimit: 1);
        await PublishAndWaitAsync(app, seller, first);
        using var client = LoggedInClient(app, seller.Id);
        using var form = PngForm(ListingPhoto);
        (await client.PostAsync($"/api/v1/listings/{first.Id}/photos", form)).StatusCode.Should().Be(HttpStatusCode.Created);

        // Act
        await PublishAndWaitAsync(app, seller, second);

        // Assert
        (await PhotosOfAsync(first.Id)).Should().ContainSingle().Which.IsGenerated.Should().BeFalse();
        (await PhotosOfAsync(second.Id)).Should().ContainSingle().Which.ContentType.Should().Be(SvgContentType);
        fake.Calls(Flux).Should().Be(1);
    }

    [Fact]
    public async Task Given_TwoModelImagesToday_When_AppStartsWithDailyLimitTwo_Then_NewListingGetsSvgWithoutCall()
    {
        // Arrange
        var clock = NoonClock(out var today);
        var seller = NewSeller();
        await SeedAsync(seller);
        await SeedModelImageAsync(seller, today.AddHours(1));
        await SeedModelImageAsync(seller, today.AddHours(2));
        var listing = NewListing(seller, published: true);
        await SeedAsync(listing);
        var fake = new FakeCloudflareHandler();
        await using var app = WithCloudflare(fake, dailyLimit: 2, clock: clock);

        // Act
        await StartAndWaitAsync(app, listing);

        // Assert
        var photo = (await PhotosOfAsync(listing.Id)).Single();
        photo.ContentType.Should().Be(SvgContentType);
        photo.IsGenerated.Should().BeTrue();
        fake.Requests.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_TwoModelImagesYesterday_When_AppStartsWithDailyLimitTwo_Then_NewListingGetsWebP()
    {
        // Arrange
        var clock = NoonClock(out var today);
        var seller = NewSeller();
        await SeedAsync(seller);
        await SeedModelImageAsync(seller, today.AddHours(-1));
        await SeedModelImageAsync(seller, today.AddHours(-2));
        var listing = NewListing(seller, published: true);
        await SeedAsync(listing);
        var fake = new FakeCloudflareHandler();
        await using var app = WithCloudflare(fake, dailyLimit: 2, clock: clock);

        // Act
        await StartAndWaitAsync(app, listing);

        // Assert
        var photo = (await PhotosOfAsync(listing.Id)).Single();
        photo.ContentType.Should().Be(WebPContentType);
        photo.IsGenerated.Should().BeTrue();
        fake.Calls(Flux).Should().Be(1);
    }

    [Fact]
    public async Task Given_DailyLimitZero_When_AppStarts_Then_ListingGetsSvgWithoutCall()
    {
        // Arrange
        var seller = NewSeller();
        var listing = NewListing(seller, published: true);
        await SeedAsync(seller, listing);
        var fake = new FakeCloudflareHandler();
        await using var app = WithCloudflare(fake, dailyLimit: 0);

        // Act
        await StartAndWaitAsync(app, listing);

        // Assert
        var photo = (await PhotosOfAsync(listing.Id)).Single();
        photo.ContentType.Should().Be(SvgContentType);
        photo.IsGenerated.Should().BeTrue();
        fake.Requests.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_AiIllustration_When_SellerUploadsRealPhoto_Then_ImageAndThumbnailFilesAreReplaced()
    {
        // Arrange
        var seller = NewSeller();
        var listing = NewListing(seller, published: true);
        var generated = Photo.CreateGenerated(
            listing, 0, new ProcessedPhoto(TestImages.WebP(80, 60), TestImages.WebP(40, 30)), CreatedAt).Value;
        await SeedAsync(seller, listing, generated);
        var storage = Factory.Services.GetRequiredService<IPhotoStorage>();
        await storage.SaveAsync(listing.Id, generated.FileName, TestImages.WebP(80, 60), WebPContentType);
        await storage.SaveAsync(listing.Id, generated.ThumbnailFileName!, TestImages.WebP(40, 30), WebPContentType);
        AuthenticateAs(seller.Id);
        using var form = PngForm(ListingPhoto);

        // Act
        var response = await Client.PostAsync($"/api/v1/listings/{listing.Id}/photos", form);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var body = await response.Content.ReadFromJsonAsync<PhotoResponse>(Json);
        body!.IsGenerated.Should().BeFalse();

        var photo = (await PhotosOfAsync(listing.Id)).Single();
        photo.Id.Should().Be(body.Id);
        photo.IsGenerated.Should().BeFalse();
        File.Exists(PhotoPath(listing.Id, generated.FileName)).Should().BeFalse();
        File.Exists(PhotoPath(listing.Id, generated.ThumbnailFileName!)).Should().BeFalse();
        File.Exists(PhotoPath(listing.Id, photo.FileName)).Should().BeTrue();
        File.Exists(PhotoPath(listing.Id, photo.ThumbnailFileName!)).Should().BeTrue();
    }

    [Theory]
    [InlineData("ImageGeneration:Provider", "Dall-E", "ImageGeneration:Provider must be Svg, Ollama or Cloudflare.")]
    [InlineData("ImageGeneration:DailyLimit", "-1", "ImageGeneration:DailyLimit must not be negative.")]
    public async Task Given_InvalidImageGenerationOption_When_StartingTheApp_Then_ThrowsOptionsValidationException(
        string key, string value, string message)
    {
        // Arrange
        await using var invalid = WithSettings(new Dictionary<string, string> { [key] = value });

        // Act
        Action act = () => invalid.CreateClient();

        // Assert
        act.Should().Throw<OptionsValidationException>().WithMessage($"*{message}*");

        var count = await QueryDbAsync(db => db.Set<Photo>().CountAsync());
        count.Should().Be(0);
    }

    // What the fake answers for one model: a status and a body, or an exception it throws.
    private sealed record Reply(HttpStatusCode Status, string Body, Exception? Failure = null)
    {
        public static Reply Image(byte[] image) =>
            new(HttpStatusCode.OK, $$$"""{"result":{"image":"{{{Convert.ToBase64String(image)}}}"}}""");

        public static Reply Text(string response) =>
            new(HttpStatusCode.OK, $$$"""{"result":{"response":"{{{response}}}"}}""");
    }

    private sealed record CloudflareRequest(string Path, string? Authorization, long? ContentLength, bool Chunked, string Body);

    // Answers by path (flux: the image model, llama: the text model) and keeps every request it got.
    private sealed class FakeCloudflareHandler : HttpMessageHandler
    {
        private readonly ConcurrentQueue<CloudflareRequest> _requests = new();

        public Reply Image { get; init; } = Reply.Image(ModelJpeg);

        public Reply Text { get; init; } = Reply.Text(LlmSubject);

        public List<CloudflareRequest> Requests => [.. _requests];

        public List<CloudflareRequest> RequestsTo(string model) =>
            _requests.Where(r => r.Path.Contains(model, StringComparison.Ordinal)).ToList();

        public int Calls(string model) => RequestsTo(model).Count;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
            var path = request.RequestUri!.AbsolutePath;
            _requests.Enqueue(new CloudflareRequest(
                path, request.Headers.Authorization?.ToString(), request.Content?.Headers.ContentLength,
                request.Headers.TransferEncodingChunked == true, body));

            var reply = path.Contains(Flux, StringComparison.Ordinal) ? Image : Text;
            if (reply.Failure is not null)
                throw reply.Failure;

            return new HttpResponseMessage(reply.Status) { Content = new StringContent(reply.Body, Encoding.UTF8, "application/json") };
        }
    }
}
