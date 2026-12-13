using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using CampusMarket.Api.Common.Translation;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Domain.Translations;
using CampusMarket.Api.Features.Listings.GetListingTranslation;
using CampusMarket.Api.Features.Listings.UpdateListing;
using CampusMarket.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace CampusMarket.IntegrationTests.Listings;

// The test host has no DEEPL_API_KEY and runs in Development, so the app's own FakeTranslator ("[EN] " prefix) answers,
// unless a test replaces the translator in a copy of the host.
public sealed class GetListingTranslationTests : IntegrationTestBase
{
    private static readonly DateTimeOffset CreatedAt = new(2026, 10, 1, 9, 0, 0, TimeSpan.Zero);

    private readonly Member _seller = Member.Create("Ion Ionescu", "ion@student.ro", CreatedAt).Value;
    private readonly Member _stranger = Member.Create("Ana Popescu", "ana@student.ro", CreatedAt).Value;
    private readonly Member _admin = Member.Create("Admin Campus", "admin@student.ro", CreatedAt).Value;

    private async Task<Listing> SeedListingAsync(bool publish = true, string title = "Manual de algebra", string? description = "Stare foarte buna")
    {
        var listing = Listing.Create(new Listing.NewListing(_seller.Id, title, Category.Textbook, Condition.Good, 50m, CreatedAt, description)).Value;
        if (publish)
            listing.Publish(CreatedAt.AddDays(30));
        await SeedAsync(_seller, _stranger, _admin, listing);
        return listing;
    }

    private WebApplicationFactory<Program> WithTranslator(CountingTranslator translator, string? permitLimit = null) =>
        Factory.WithWebHostBuilder(builder =>
        {
            if (permitLimit is not null)
                builder.UseSetting("RateLimiting:TranslationPermitLimit", permitLimit);
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<ITranslator>();
                services.AddSingleton<ITranslator>(translator);
            });
        });

    private static HttpClient ClientOf(WebApplicationFactory<Program> app, Guid? memberId = null, string role = "Student")
    {
        var client = app.CreateClient();
        if (memberId is { } id)
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", TestTokens.Create(id, role));
        return client;
    }

    private Task<List<ListingTranslation>> StoredAsync() =>
        QueryDbAsync(db => db.ListingTranslations.AsNoTracking().ToListAsync());

    [Fact]
    public async Task Given_ActiveListing_When_GettingTranslationWithoutToken_Then_Returns200WithFakeTranslation()
    {
        // Arrange
        var listing = await SeedListingAsync();

        // Act
        var response = await Client.GetAsync($"/api/v1/listings/{listing.Id}/translation?lang=en");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<GetListingTranslationResponse>(Json);
        body.Should().Be(new GetListingTranslationResponse(
            listing.Id, "en", "[EN] Manual de algebra", "[EN] Stare foarte buna", "ro", false));

        var stored = (await StoredAsync()).Should().ContainSingle().Subject;
        stored.ListingId.Should().Be(listing.Id);
        stored.TargetLanguage.Should().Be("en");
        stored.Title.Should().Be("[EN] Manual de algebra");
        stored.SourceLanguage.Should().Be("ro");
        stored.SourceHash.Should().Be(ListingTranslation.HashOf("Manual de algebra", "Stare foarte buna"));
    }

    [Fact]
    public async Task Given_NoLangParameter_When_GettingTranslation_Then_DefaultsToEnglish()
    {
        var listing = await SeedListingAsync();

        var response = await Client.GetAsync($"/api/v1/listings/{listing.Id}/translation");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadFromJsonAsync<GetListingTranslationResponse>(Json))!.Language.Should().Be("en");
    }

    [Fact]
    public async Task Given_RomanianTarget_When_GettingTranslation_Then_FakeSaysTheSourceIsEnglish()
    {
        var listing = await SeedListingAsync(title: "Algebra book", description: null);

        var response = await Client.GetAsync($"/api/v1/listings/{listing.Id}/translation?lang=ro");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<GetListingTranslationResponse>(Json);
        body!.Language.Should().Be("ro");
        body.SourceLanguage.Should().Be("en");
        body.Title.Should().Be("[RO] Algebra book");
        body.Description.Should().BeNull();
    }

    [Fact]
    public async Task Given_UnsupportedLanguage_When_GettingTranslation_Then_Returns400()
    {
        var listing = await SeedListingAsync();

        var response = await Client.GetAsync($"/api/v1/listings/{listing.Id}/translation?lang=xx");

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadFromJsonAsync<ProblemResponse>(Json))!.Code.Should().Be("Translation.UnsupportedLanguage");
        (await StoredAsync()).Should().BeEmpty();
    }

    [Fact]
    public async Task Given_UnknownId_When_GettingTranslation_Then_Returns404()
    {
        await SeedListingAsync();

        var response = await Client.GetAsync($"/api/v1/listings/{Guid.NewGuid()}/translation?lang=en");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await response.Content.ReadFromJsonAsync<ProblemResponse>(Json))!.Code.Should().Be("Listing.NotFound");
    }

    [Fact]
    public async Task Given_Draft_When_AnonymousOrStrangerGetsTranslation_Then_Returns404AndNothingIsStored()
    {
        var draft = await SeedListingAsync(publish: false);

        var anonymous = await Client.GetAsync($"/api/v1/listings/{draft.Id}/translation?lang=en");
        AuthenticateAs(_stranger.Id);
        var stranger = await Client.GetAsync($"/api/v1/listings/{draft.Id}/translation?lang=en");

        anonymous.StatusCode.Should().Be(HttpStatusCode.NotFound);
        stranger.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await StoredAsync()).Should().BeEmpty();
    }

    [Fact]
    public async Task Given_Draft_When_SellerGetsTranslation_Then_Returns200()
    {
        var draft = await SeedListingAsync(publish: false);
        AuthenticateAs(_seller.Id);

        var response = await Client.GetAsync($"/api/v1/listings/{draft.Id}/translation?lang=en");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Given_Draft_When_AdminGetsTranslation_Then_Returns200()
    {
        var draft = await SeedListingAsync(publish: false);
        AuthenticateAs(_admin.Id, "Admin");

        var response = await Client.GetAsync($"/api/v1/listings/{draft.Id}/translation?lang=en");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Given_SuspendedSeller_When_StrangerGetsTranslation_Then_Returns404ButAdminGets200()
    {
        _seller.Suspend(_admin.Id, "Scam", DateTimeOffset.UtcNow.AddDays(30), DateTimeOffset.UtcNow);
        var listing = await SeedListingAsync();

        var anonymous = await Client.GetAsync($"/api/v1/listings/{listing.Id}/translation?lang=en");
        AuthenticateAs(_admin.Id, "Admin");
        var admin = await Client.GetAsync($"/api/v1/listings/{listing.Id}/translation?lang=en");

        anonymous.StatusCode.Should().Be(HttpStatusCode.NotFound);
        admin.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Given_SecondRequest_When_GettingTranslation_Then_ServedFromTheCache()
    {
        var listing = await SeedListingAsync();
        var translator = new CountingTranslator();
        using var app = WithTranslator(translator);
        using var client = ClientOf(app);

        var first = await client.GetFromJsonAsync<GetListingTranslationResponse>($"/api/v1/listings/{listing.Id}/translation?lang=en", Json);
        var createdAt = (await StoredAsync()).Single().CreatedAt;
        var second = await client.GetFromJsonAsync<GetListingTranslationResponse>($"/api/v1/listings/{listing.Id}/translation?lang=en", Json);

        second.Should().Be(first);
        translator.Calls.Should().Be(1);
        var stored = (await StoredAsync()).Should().ContainSingle().Subject;
        stored.CreatedAt.ToMicroseconds().Should().Be(createdAt.ToMicroseconds());
    }

    [Fact]
    public async Task Given_ListingEditedAfterTranslation_When_GettingTranslation_Then_TranslatesAgainAndKeepsOneRow()
    {
        var listing = await SeedListingAsync();
        var translator = new CountingTranslator();
        using var app = WithTranslator(translator);
        using var anonymous = ClientOf(app);
        using var seller = ClientOf(app, _seller.Id);
        await anonymous.GetAsync($"/api/v1/listings/{listing.Id}/translation?lang=en");

        var update = await seller.PutAsJsonAsync($"/api/v1/listings/{listing.Id}",
            new UpdateListingRequest("Manual de analiza", Category.Textbook, Condition.Good, 50m, "Stare foarte buna"), Json);
        var body = await anonymous.GetFromJsonAsync<GetListingTranslationResponse>($"/api/v1/listings/{listing.Id}/translation?lang=en", Json);

        update.StatusCode.Should().Be(HttpStatusCode.NoContent);
        translator.Calls.Should().Be(2);
        body!.Title.Should().Be("EN: Manual de analiza");
        var stored = (await StoredAsync()).Should().ContainSingle().Subject;
        stored.SourceHash.Should().Be(ListingTranslation.HashOf("Manual de analiza", "Stare foarte buna"));
    }

    [Fact]
    public async Task Given_SourceEqualsTarget_When_GettingTranslation_Then_ReturnsTheOriginalAndDoesNotAskAgain()
    {
        var listing = await SeedListingAsync(title: "Algebra book", description: "Good condition");
        var translator = new CountingTranslator { SourceLanguage = "EN" };
        using var app = WithTranslator(translator);
        using var client = ClientOf(app);

        var first = await client.GetFromJsonAsync<GetListingTranslationResponse>($"/api/v1/listings/{listing.Id}/translation?lang=en", Json);
        var second = await client.GetFromJsonAsync<GetListingTranslationResponse>($"/api/v1/listings/{listing.Id}/translation?lang=en", Json);

        first.Should().Be(new GetListingTranslationResponse(listing.Id, "en", "Algebra book", "Good condition", "en", true));
        second.Should().Be(first);
        translator.Calls.Should().Be(1);
        (await StoredAsync()).Should().ContainSingle().Which.IsOriginal.Should().BeTrue();
    }

    [Fact]
    public async Task Given_UnavailableTranslator_When_GettingTranslation_Then_Returns503AndStoresNothing()
    {
        var listing = await SeedListingAsync();
        using var app = WithTranslator(new CountingTranslator { Unavailable = true });
        using var client = ClientOf(app);

        var response = await client.GetAsync($"/api/v1/listings/{listing.Id}/translation?lang=en");

        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        (await response.Content.ReadFromJsonAsync<ProblemResponse>(Json))!.Code.Should().Be("Translation.Unavailable");
        (await StoredAsync()).Should().BeEmpty();
    }

    [Fact]
    public async Task Given_QuotaExceeded_When_GettingTranslation_Then_Returns503WithQuotaCodeAndStoresNothing()
    {
        var listing = await SeedListingAsync();
        using var app = WithTranslator(new CountingTranslator { IsQuotaExceeded = true });
        using var client = ClientOf(app);

        var response = await client.GetAsync($"/api/v1/listings/{listing.Id}/translation?lang=en");

        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        (await response.Content.ReadFromJsonAsync<ProblemResponse>(Json))!.Code.Should().Be("Translation.QuotaExceeded");
        (await StoredAsync()).Should().BeEmpty();
    }

    [Fact]
    public async Task Given_ProductionWithoutKey_When_GettingTranslation_Then_AppStartsAndAnswers503()
    {
        var listing = await SeedListingAsync();
        using var app = Factory.WithWebHostBuilder(builder => builder.UseEnvironment("Production"));
        using var client = app.CreateClient();

        var response = await client.GetAsync($"/api/v1/listings/{listing.Id}/translation?lang=en");

        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        (await response.Content.ReadFromJsonAsync<ProblemResponse>(Json))!.Code.Should().Be("Translation.Unavailable");
    }

    [Fact]
    public async Task Given_MoreRequestsThanThePermitLimit_When_GettingTranslation_Then_Returns429()
    {
        var listing = await SeedListingAsync();
        using var app = WithTranslator(new CountingTranslator(), permitLimit: "3");
        using var client = ClientOf(app);
        var url = $"/api/v1/listings/{listing.Id}/translation?lang=en";

        var statuses = new List<HttpStatusCode>();
        for (var i = 0; i < 4; i++)
            statuses.Add((await client.GetAsync(url)).StatusCode);

        statuses.Should().Equal(HttpStatusCode.OK, HttpStatusCode.OK, HttpStatusCode.OK, HttpStatusCode.TooManyRequests);
    }

    [Fact]
    public async Task Given_TranslatedListing_When_SellerDeletesIt_Then_ItsTranslationsAreDeletedAndOthersStay()
    {
        var listing = await SeedListingAsync();
        var other = Listing.Create(new Listing.NewListing(_seller.Id, "Notite de analiza", Category.Notes, Condition.Good, 20m, CreatedAt)).Value;
        other.Publish(CreatedAt.AddDays(30));
        await SeedAsync(other);
        await Client.GetAsync($"/api/v1/listings/{listing.Id}/translation?lang=en");
        await Client.GetAsync($"/api/v1/listings/{other.Id}/translation?lang=en");
        await Client.GetAsync($"/api/v1/listings/{listing.Id}/translation?lang=ro");
        (await StoredAsync()).Should().HaveCount(3);
        AuthenticateAs(_seller.Id);

        var response = await Client.DeleteAsync($"/api/v1/listings/{listing.Id}");

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await StoredAsync()).Should().ContainSingle().Which.ListingId.Should().Be(other.Id);
    }
}
