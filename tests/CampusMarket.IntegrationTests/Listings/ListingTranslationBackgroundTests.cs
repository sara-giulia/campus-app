using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using CampusMarket.Api.Common.Translation;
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
using Microsoft.Extensions.Logging;

namespace CampusMarket.IntegrationTests.Listings;

// The background translation (after publish and update) and the backfill at startup. Each test starts a copy of the
// API on the same database with Translation:BackgroundEnabled on and a counting translator; the listings are saved
// before the copy starts, because the backfill reads them once, at start.
public sealed class ListingTranslationBackgroundTests : IntegrationTestBase
{
    private static readonly string ServiceCategory = typeof(TranslationService).FullName!;
    private static readonly string BackfillCategory = typeof(TranslationBackfillService).FullName!;

    private static readonly DateTimeOffset CreatedAt = new(2026, 10, 1, 9, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan Expected = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan NotExpected = TimeSpan.FromSeconds(1);

    private readonly Member _seller = Member.Create("Ion Ionescu", "ion@student.ro", CreatedAt).Value;
    private readonly CapturingLoggerProvider _logs = new();
    private readonly CountingTranslator _translator = new();

    private Listing NewListing(string title, bool publish)
    {
        var listing = Listing.Create(new Listing.NewListing(_seller.Id, title, Category.Textbook, Condition.Good, 50m, CreatedAt, "Stare buna")).Value;
        if (publish)
            listing.Publish(CreatedAt.AddDays(30));
        return listing;
    }

    private static ListingTranslation FreshRow(Listing listing) =>
        ListingTranslation.Create(listing.Id, "en", "Existing", null, "ro", ListingTranslation.HashOf(listing.Title, listing.Description), CreatedAt);

    private HttpClient StartBackground(bool asSeller = true)
    {
        var app = Factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Translation:BackgroundEnabled", "true");
            builder.UseSetting("Translation:BackfillPauseSeconds", "0");
            builder.ConfigureLogging(logging => logging
                .AddProvider(_logs)
                .AddFilter<CapturingLoggerProvider>(ServiceCategory, LogLevel.Debug)
                .AddFilter<CapturingLoggerProvider>(BackfillCategory, LogLevel.Debug));
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<ITranslator>();
                services.AddSingleton<ITranslator>(_translator);
            });
        });
        var client = app.CreateClient();
        if (asSeller)
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", TestTokens.Create(_seller.Id));
        return client;
    }

    // Polls every 50 ms until the condition holds or the time runs out; the only place with Task.Delay.
    private static async Task<bool> WaitUntilAsync(Func<Task<bool>> condition, TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < deadline)
        {
            if (await condition())
                return true;

            await Task.Delay(50);
        }

        return await condition();
    }

    private Task<List<ListingTranslation>> StoredAsync() =>
        QueryDbAsync(db => db.ListingTranslations.AsNoTracking().ToListAsync());

    private bool Logged(string category, LogLevel level, string text) =>
        _logs.Entries.Any(e => e.Category == category && e.Level == level && e.Message.Contains(text));

    [Fact]
    public async Task Given_Draft_When_Publishing_Then_AnEnglishTranslationAppearsInTheBackground()
    {
        // Arrange
        var draft = NewListing("Manual de algebra", publish: false);
        await SeedAsync(_seller, draft);
        using var client = StartBackground();

        // Act
        var response = await client.PostAsync($"/api/v1/listings/{draft.Id}/publish", null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await WaitUntilAsync(async () => (await StoredAsync()).Count == 1, Expected)).Should().BeTrue();
        var stored = (await StoredAsync()).Single();
        stored.ListingId.Should().Be(draft.Id);
        stored.TargetLanguage.Should().Be("en");
        stored.Title.Should().Be("EN: Manual de algebra");
        stored.SourceHash.Should().Be(ListingTranslation.HashOf("Manual de algebra", "Stare buna"));
    }

    [Fact]
    public async Task Given_TranslatedListing_When_Updating_Then_TheTranslationIsMadeAgainInTheBackground()
    {
        // Arrange: the row is fresh, so the startup backfill leaves it alone.
        var listing = NewListing("Manual de algebra", publish: true);
        await SeedAsync(_seller, listing);
        await SeedAsync(FreshRow(listing));
        using var client = StartBackground();

        // Act
        var response = await client.PutAsJsonAsync($"/api/v1/listings/{listing.Id}",
            new UpdateListingRequest("Manual de analiza", Category.Textbook, Condition.Good, 50m, "Stare buna"), Json);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        var newHash = ListingTranslation.HashOf("Manual de analiza", "Stare buna");
        (await WaitUntilAsync(async () => (await StoredAsync()).Single().SourceHash == newHash, Expected)).Should().BeTrue();
        (await StoredAsync()).Single().Title.Should().Be("EN: Manual de analiza");
    }

    [Fact]
    public async Task Given_Draft_When_Updating_Then_NoTranslationIsMade()
    {
        var draft = NewListing("Manual de algebra", publish: false);
        await SeedAsync(_seller, draft);
        using var client = StartBackground();

        var response = await client.PutAsJsonAsync($"/api/v1/listings/{draft.Id}",
            new UpdateListingRequest("Manual de analiza", Category.Textbook, Condition.Good, 50m, "Stare buna"), Json);

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await WaitUntilAsync(() => Task.FromResult(Logged(ServiceCategory, LogLevel.Warning, "Translation.NotActive")), Expected))
            .Should().BeTrue();
        (await StoredAsync()).Should().BeEmpty();
        _translator.Calls.Should().Be(0);
    }

    [Fact]
    public async Task Given_QuotaExceeded_When_Publishing_Then_TheRequestStillSucceedsAndAWarningIsLogged()
    {
        var draft = NewListing("Manual de algebra", publish: false);
        await SeedAsync(_seller, draft);
        _translator.IsQuotaExceeded = true;
        using var client = StartBackground();

        var response = await client.PostAsync($"/api/v1/listings/{draft.Id}/publish", null);

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await WaitUntilAsync(() => Task.FromResult(Logged(ServiceCategory, LogLevel.Warning, "quota")), Expected))
            .Should().BeTrue();
        (await StoredAsync()).Should().BeEmpty();
    }

    [Fact]
    public async Task Given_ListingsBeforeStart_When_TheAppStarts_Then_TheBackfillTranslatesOnlyTheActiveOnesWithoutAFreshRow()
    {
        // Arrange
        var missing = NewListing("Fara traducere", publish: true);
        var stale = NewListing("Traducere veche", publish: true);
        var fresh = NewListing("Traducere buna", publish: true);
        var draft = NewListing("Ciorna", publish: false);
        var hidden = NewListing("Ascuns", publish: true);
        hidden.Hide();
        await SeedAsync(_seller, missing, stale, fresh, draft, hidden);
        await SeedAsync(
            ListingTranslation.Create(stale.Id, "en", "Old", null, "ro", "hash-of-an-older-text", CreatedAt),
            FreshRow(fresh));

        // Act
        using var client = StartBackground(asSeller: false);

        // Assert
        (await WaitUntilAsync(async () => (await StoredAsync()).Count(t => t.Title.StartsWith("EN: ")) == 2, Expected))
            .Should().BeTrue();
        var rows = (await StoredAsync()).ToDictionary(t => t.ListingId);
        rows.Keys.Should().BeEquivalentTo([missing.Id, stale.Id, fresh.Id]);
        rows[missing.Id].Title.Should().Be("EN: Fara traducere");
        rows[stale.Id].Title.Should().Be("EN: Traducere veche");
        rows[stale.Id].SourceHash.Should().Be(ListingTranslation.HashOf(stale.Title, stale.Description));
        rows[fresh.Id].Title.Should().Be("Existing");
        _translator.Calls.Should().Be(2);
        (await WaitUntilAsync(() => Task.FromResult(Logged(BackfillCategory, LogLevel.Information, "translated 2 of 2")), Expected))
            .Should().BeTrue();
    }

    [Fact]
    public async Task Given_NothingToTranslate_When_TheAppStarts_Then_TheBackfillOnlyLogsIt()
    {
        var fresh = NewListing("Traducere buna", publish: true);
        await SeedAsync(_seller, fresh);
        await SeedAsync(FreshRow(fresh));

        using var client = StartBackground(asSeller: false);

        (await WaitUntilAsync(() => Task.FromResult(Logged(BackfillCategory, LogLevel.Information, "already has an English translation")), Expected))
            .Should().BeTrue();
        _translator.Calls.Should().Be(0);
    }

    [Fact]
    public async Task Given_QuotaExceeded_When_TheAppStarts_Then_TheBackfillStopsAndLogsIt()
    {
        var first = NewListing("Unu", publish: true);
        var second = NewListing("Doi", publish: true);
        await SeedAsync(_seller, first, second);
        _translator.IsQuotaExceeded = true;

        using var client = StartBackground(asSeller: false);

        (await WaitUntilAsync(() => Task.FromResult(Logged(BackfillCategory, LogLevel.Information, "stopped early: True")), Expected))
            .Should().BeTrue();
        _translator.Calls.Should().Be(1);
        (await StoredAsync()).Should().BeEmpty();
        await Task.Delay(NotExpected);
        _translator.Calls.Should().Be(1);
    }
}
