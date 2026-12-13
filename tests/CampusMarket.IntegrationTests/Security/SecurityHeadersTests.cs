using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using CampusMarket.Api.Domain.Categories;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.Photos;
using CampusMarket.Api.Features.Photos;
using CampusMarket.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CampusMarket.IntegrationTests.Security;

// SecurityHeadersMiddleware: the OWASP headers on every response (success, 404, 500), the strict CSP on the
// API paths, the script rule on the frontend paths (not on /scalar), HSTS only in Production, and an endpoint's own value kept.
public sealed class SecurityHeadersTests : IntegrationTestBase
{
    private const string ApiCsp = "default-src 'none'; frame-ancestors 'none'";
    private const string DocsCsp = "object-src 'none'; base-uri 'self'; frame-ancestors 'none'";
    private const string PageCsp =
        "script-src 'self' 'sha256-qya3Jb5Zg2rNkPkocfE5HBQNgwf5FUIHKizDbvYYyus=' https://accounts.google.com/gsi/client; "
        + DocsCsp;
    private const string Hsts = "max-age=31536000";
    private const int SeededCategories = 5;
    private static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(1);

    private static readonly Guid SellerId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly DateTimeOffset CreatedAt = new(2026, 10, 1, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Given_ApiRequest_When_Answered_Then_HasEverySecurityHeaderAndNoHstsOutsideProduction()
    {
        // Act
        var response = await Client.GetAsync("/api/v1/categories");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        AssertCommonHeaders(response, ApiCsp);
        response.Headers.Contains("Strict-Transport-Security").Should().BeFalse();

        var categories = await QueryDbAsync(db => db.Set<ListingCategory>().CountAsync());
        categories.Should().Be(SeededCategories);
    }

    [Fact]
    public async Task Given_UnknownRoute_When_Answered404_Then_HasEverySecurityHeader()
    {
        // Act
        var response = await Client.GetAsync("/api/v1/does-not-exist");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem!.Code.Should().Be("Route.NotFound");
        AssertCommonHeaders(response, ApiCsp);

        var listings = await QueryDbAsync(db => db.Set<Listing>().CountAsync());
        listings.Should().Be(0);
    }

    [Fact]
    public async Task Given_UnhandledException_When_Answered500_Then_HasEverySecurityHeader()
    {
        // Arrange
        var listing = Listing.Create(new Listing.NewListing(SellerId, "Manual POO", Category.Textbook, Condition.Good, 50m, CreatedAt)).Value;
        await SeedAsync(listing);
        await using var throwing = Factory.WithWebHostBuilder(b =>
            b.ConfigureTestServices(s => s.AddScoped<IUnitOfWork, ThrowingUnitOfWork>()));
        using var client = TestHelpers.LoggedInClient(throwing, SellerId);

        // Act
        var response = await client.PostAsync($"/api/v1/listings/{listing.Id}/publish", content: null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.InternalServerError);
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem!.Code.Should().Be("Server.Error");
        AssertCommonHeaders(response, ApiCsp);

        var saved = await QueryDbAsync(db => db.Set<Listing>().AsNoTracking().SingleAsync());
        saved.Status.Should().Be(ListingStatus.Draft);
        saved.Version.Should().Be(1);
    }

    [Theory]
    [InlineData("/api/v1/categories")]
    [InlineData("/health")]
    [InlineData("/health/live")]
    [InlineData("/openapi/v1.json")]
    [InlineData("/API/v1/categories")]
    [InlineData("/HEALTH")]
    public async Task Given_ApiPath_When_Answered_Then_HasStrictCsp(string path)
    {
        // Act
        var response = await Client.GetAsync(path);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        AssertCommonHeaders(response, ApiCsp);

        var categories = await QueryDbAsync(db => db.Set<ListingCategory>().CountAsync());
        categories.Should().Be(SeededCategories);
    }

    [Theory]
    [InlineData("/profile")]
    [InlineData("/listings/123")]
    [InlineData("/apiary")]
    [InlineData("/")]
    [InlineData("/sw.js")]
    public async Task Given_FrontendPath_When_Answered_Then_HasPageCspWithScriptRule(string path)
    {
        // Act
        var response = await Client.GetAsync(path);

        // Assert
        // No wwwroot in the tests: the SPA fallback and the static files answer 404.
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        AssertCommonHeaders(response, PageCsp);

        var listings = await QueryDbAsync(db => db.Set<Listing>().CountAsync());
        listings.Should().Be(0);
    }

    [Theory]
    [InlineData("/scalar/")]
    [InlineData("/SCALAR/")]
    public async Task Given_ScalarPage_When_Answered_Then_HasNoScriptRuleBecauseItUsesAnInlineScript(string path)
    {
        // Act
        var response = await Client.GetAsync(path);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).Should().Contain("<script type=\"module\">");
        AssertCommonHeaders(response, DocsCsp);

        var listings = await QueryDbAsync(db => db.Set<Listing>().CountAsync());
        listings.Should().Be(0);
    }

    [Fact]
    public async Task Given_FrontendIndexHtml_When_ServingAPage_Then_CspAllowsItsInlineScript()
    {
        // Arrange: browsers hash the script text with LF line endings, whatever the checkout used.
        var html = (await File.ReadAllTextAsync(TestHelpers.FindRepoFile("frontend", "index.html")))
            .ReplaceLineEndings("\n");
        var script = Regex.Matches(html, "<script>(.*?)</script>", RegexOptions.Singleline, RegexTimeout)
            .Should().ContainSingle().Which.Groups[1].Value;
        var hash = Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(script)));

        // Act
        var response = await Client.GetAsync("/profile");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        response.Headers.GetValues("Content-Security-Policy").Should().ContainSingle()
            .Which.Should().Contain($"'sha256-{hash}'");

        var listings = await QueryDbAsync(db => db.Set<Listing>().CountAsync());
        listings.Should().Be(0);
    }

    [Fact]
    public async Task Given_PublishedListing_When_GettingOgPage_Then_Returns200HtmlWithStrictCsp()
    {
        // Arrange
        var listing = Listing.Create(new Listing.NewListing(SellerId, "Manual POO", Category.Textbook, Condition.Good, 50m, CreatedAt)).Value;
        listing.Publish(DateTimeOffset.UtcNow.AddDays(30).ToMicroseconds());
        await SeedAsync(listing);

        // Act
        var response = await Client.GetAsync($"/api/v1/listings/{listing.Id}/og");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentType!.MediaType.Should().Be("text/html");
        (await response.Content.ReadAsStringAsync()).Should().Contain("og:title").And.Contain("Manual POO");
        AssertCommonHeaders(response, ApiCsp);

        var saved = await QueryDbAsync(db => db.Set<Listing>().AsNoTracking().SingleAsync());
        saved.Status.Should().Be(ListingStatus.Active);
    }

    [Fact]
    public async Task Given_EndpointWithItsOwnCsp_When_GettingPhotoFile_Then_ItsCspIsKeptAndTheOtherHeadersAreAdded()
    {
        // Arrange
        var listing = Listing.Create(new Listing.NewListing(SellerId, "Manual POO", Category.Textbook, Condition.Good, 50m, CreatedAt)).Value;
        await SeedAsync(listing);
        AuthenticateAs(SellerId);
        using var form = TestHelpers.PngForm(TestImages.Png(40, 30));
        var upload = await Client.PostAsync($"/api/v1/listings/{listing.Id}/photos", form);
        upload.StatusCode.Should().Be(HttpStatusCode.Created);
        var photo = (await upload.Content.ReadFromJsonAsync<PhotoResponse>(Json))!;
        Client.DefaultRequestHeaders.Authorization = null;

        // Act
        var response = await Client.GetAsync($"/api/v1/photos/{photo.Id}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Headers.GetValues("Content-Security-Policy").Should().ContainSingle().Which.Should().Be("default-src 'none'");
        response.Headers.GetValues("X-Content-Type-Options").Should().ContainSingle().Which.Should().Be("nosniff");
        response.Headers.GetValues("X-Frame-Options").Should().ContainSingle().Which.Should().Be("DENY");
        response.Headers.GetValues("Referrer-Policy").Should().ContainSingle().Which.Should().Be("strict-origin-when-cross-origin");

        var photos = await QueryDbAsync(db => db.Set<Photo>().CountAsync());
        photos.Should().Be(1);
    }

    [Fact]
    public async Task Given_Production_When_Answered_Then_SendsHsts()
    {
        // Arrange
        await using var production = Factory.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Production");
            builder.UseSetting("Jwt:Key", new string('k', 40));
        });
        using var client = production.CreateClient();

        // Act
        var response = await client.GetAsync("/health");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Headers.GetValues("Strict-Transport-Security").Should().ContainSingle().Which.Should().Be(Hsts);
        AssertCommonHeaders(response, ApiCsp);

        var listings = await QueryDbAsync(db => db.Set<Listing>().CountAsync());
        listings.Should().Be(0);
    }

    private static void AssertCommonHeaders(HttpResponseMessage response, string expectedCsp)
    {
        response.Headers.GetValues("X-Content-Type-Options").Should().ContainSingle().Which.Should().Be("nosniff");
        response.Headers.GetValues("X-Frame-Options").Should().ContainSingle().Which.Should().Be("DENY");
        response.Headers.GetValues("Referrer-Policy").Should().ContainSingle().Which.Should().Be("strict-origin-when-cross-origin");
        response.Headers.GetValues("Content-Security-Policy").Should().ContainSingle().Which.Should().Be(expectedCsp);
    }
}
