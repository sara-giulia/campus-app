using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using CampusMarket.Api.Common.Search;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Features.Listings.GetListingDuplicates;
using CampusMarket.Api.Infrastructure.Background;
using CampusMarket.Api.Infrastructure.Search;
using CampusMarket.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CampusMarket.IntegrationTests.Listings;

// GET /api/v1/listings/{id}/duplicates on PostgreSQL. The vectors come from FakeTextEmbedder (known
// directions: two laptops have similarity 1, a laptop and an umbrella 0), never from the real model.
public sealed class GetListingDuplicatesTests : IntegrationTestBase
{
    private static readonly Guid SellerId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid OtherSellerId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid BuyerId = Guid.Parse("44444444-4444-4444-4444-444444444444");
    private static readonly DateTimeOffset CreatedAt = new(2026, 10, 1, 9, 0, 0, TimeSpan.Zero);

    private const string FinderCategory = "CampusMarket.Api.Infrastructure.Search.DuplicateListingFinder";
    private const string DraftTitle = "Laptop Dell Latitude";
    private const string DraftDescription = "16GB RAM, SSD 512GB.";

    private readonly CapturingLoggerProvider _logs = new();
    private readonly FakeTextEmbedder _embedder = new();

    private static string Url(Guid id) => $"/api/v1/listings/{id}/duplicates";

    // A copy of the API on the same database with the fake embedder, so DuplicateListingFinder is used.
    // ListingIndexService is removed: it would compute and save vectors at start and change ListingCalls,
    // while these tests decide themselves which vectors are stored.
    private WebApplicationFactory<Program> WithEmbedder(params (string Key, string Value)[] settings) =>
        Factory.WithWebHostBuilder(builder =>
        {
            foreach (var (key, value) in settings)
                builder.UseSetting(key, value);
            builder.ConfigureLogging(logging => logging.AddProvider(_logs));
            builder.ConfigureTestServices(services =>
            {
                services.AddSingleton<ITextEmbedder>(_embedder);
                var indexService = services.Single(d =>
                    d.ServiceType == typeof(IHostedService) && d.ImplementationType == typeof(ListingIndexService));
                services.Remove(indexService);
            });
        });

    private static HttpClient LoggedInClient(WebApplicationFactory<Program> app, Guid memberId, string role = "Student")
    {
        var client = app.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", TestTokens.Create(memberId, role));
        return client;
    }

    private static Listing Draft() =>
        Listing.Create(new Listing.NewListing(SellerId, DraftTitle, Category.Electronics, Condition.Good, 1500m, CreatedAt, DraftDescription)).Value;

    private static Listing Active(string title, DateTimeOffset createdAt, Guid? sellerId = null, string? description = null)
    {
        var listing = Listing.Create(new Listing.NewListing(sellerId ?? SellerId, title, Category.Electronics, Condition.Good, 1200m, createdAt, description)).Value;
        listing.Publish(DateTimeOffset.UtcNow.AddDays(30).ToMicroseconds());
        return listing;
    }

    // A listing of the seller with the same text as the draft (one hour newer), in the given status.
    private static Listing SameTextInStatus(ListingStatus status)
    {
        var listing = Listing.Create(new Listing.NewListing(SellerId, DraftTitle, Category.Electronics, Condition.Good, 1500m, CreatedAt.AddHours(1), DraftDescription)).Value;
        switch (status)
        {
            case ListingStatus.Draft:
                break;
            case ListingStatus.Expired:
                listing.Publish(DateTimeOffset.UtcNow.AddDays(-1).ToMicroseconds());
                listing.Expire(DateTimeOffset.UtcNow).Should().BeTrue();
                break;
            case ListingStatus.Hidden:
                listing.Publish(DateTimeOffset.UtcNow.AddDays(30).ToMicroseconds());
                listing.Hide();
                break;
            default:
                listing.Publish(DateTimeOffset.UtcNow.AddDays(30).ToMicroseconds());
                break;
        }

        if (status is ListingStatus.Reserved or ListingStatus.Sold)
        {
            var reservation = listing.Reserve(BuyerId, DateTimeOffset.UtcNow).Value;
            if (status == ListingStatus.Sold)
                listing.ConfirmSale(reservation.Id, DateTimeOffset.UtcNow);
        }

        listing.Status.Should().Be(status);
        return listing;
    }

    // The vector FakeTextEmbedder gives to a text, made with its own instance so the test's call counters do not move.
    private static float[] VectorOf(string title, string? description = null) =>
        new FakeTextEmbedder().EmbedListing(title, description);

    private static ListingEmbedding StoredRow(Guid listingId, float[] vector, string model, string textHash) =>
        ListingEmbedding.Create(listingId, vector, model, textHash, CreatedAt);

    private Task<List<ListingEmbedding>> EmbeddingsAsync() =>
        QueryDbAsync(db => db.Set<ListingEmbedding>().AsNoTracking().OrderBy(e => e.ListingId).ToListAsync());

    private Task<List<Listing>> ListingsAsync() =>
        QueryDbAsync(db => db.Set<Listing>().AsNoTracking().OrderBy(l => l.Id).ToListAsync());

    // The draft is still a draft, Version 1: the check never changes it.
    private async Task DraftIsUnchangedAsync(Guid draftId)
    {
        var draft = await QueryDbAsync(db => db.Set<Listing>().AsNoTracking().SingleAsync(l => l.Id == draftId));
        draft.Status.Should().Be(ListingStatus.Draft);
        draft.Version.Should().Be(1);
    }

    private static async Task<GetListingDuplicatesResponse> ReadOkAsync(HttpResponseMessage response)
    {
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<GetListingDuplicatesResponse>(Json))!;
    }

    [Fact]
    public async Task Given_NoToken_When_CheckingDuplicates_Then_Returns401()
    {
        // Arrange
        var draft = Draft();
        await SeedAsync(draft);

        // Act
        var response = await Client.GetAsync(Url(draft.Id));

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");

        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem!.Status.Should().Be((int)HttpStatusCode.Unauthorized);
        problem.Code.Should().Be("Auth.Unauthorized");
        problem.Instance.Should().Be(Url(draft.Id));
        problem.TraceId.Should().NotBeEmpty();

        await DraftIsUnchangedAsync(draft.Id);
    }

    [Theory]
    [InlineData("22222222-2222-2222-2222-222222222222", "Student")]
    [InlineData("33333333-3333-3333-3333-333333333333", "Admin")]
    public async Task Given_NotTheSeller_When_CheckingDuplicates_Then_Returns403NotOwner(string memberId, string role)
    {
        // Arrange
        var draft = Draft();
        await SeedAsync(draft);
        AuthenticateAs(Guid.Parse(memberId), role);

        // Act
        var response = await Client.GetAsync(Url(draft.Id));

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");

        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem!.Code.Should().Be("Listing.NotOwner");
        await DraftIsUnchangedAsync(draft.Id);
    }

    [Fact]
    public async Task Given_UnknownId_When_CheckingDuplicates_Then_Returns404()
    {
        // Arrange
        var draft = Draft();
        await SeedAsync(draft);
        AuthenticateAs(SellerId);

        // Act
        var response = await Client.GetAsync(Url(Guid.NewGuid()));

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);

        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem!.Code.Should().Be("Listing.NotFound");
        await DraftIsUnchangedAsync(draft.Id);
    }

    [Theory]
    [InlineData(ListingStatus.Active)]
    [InlineData(ListingStatus.Reserved)]
    [InlineData(ListingStatus.Sold)]
    [InlineData(ListingStatus.Hidden)]
    [InlineData(ListingStatus.Expired)]
    public async Task Given_ListingThatIsNotADraft_When_CheckingDuplicates_Then_Returns400NotDraft(ListingStatus status)
    {
        // Arrange
        var listing = SameTextInStatus(status);
        await SeedAsync(listing);
        AuthenticateAs(SellerId);

        // Act
        var response = await Client.GetAsync(Url(listing.Id));

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem!.Code.Should().Be("Listing.NotDraft");
        var saved = await QueryDbAsync(db => db.Set<Listing>().AsNoTracking().SingleAsync());
        saved.Status.Should().Be(status);
        saved.Version.Should().Be(listing.Version);
    }

    [Fact]
    public async Task Given_SearchModelOff_When_CheckingDuplicates_Then_Returns200NotChecked()
    {
        // Arrange: the base Factory has no ITextEmbedder, so NoDuplicateListingFinder answers.
        var draft = Draft();
        var duplicate = Active(DraftTitle, CreatedAt.AddHours(1), description: DraftDescription);
        await SeedAsync(draft, duplicate);
        AuthenticateAs(SellerId);

        // Act
        var response = await Client.GetAsync(Url(draft.Id));

        // Assert
        var body = await ReadOkAsync(response);
        body.Checked.Should().BeFalse();
        body.Items.Should().BeEmpty();

        await DraftIsUnchangedAsync(draft.Id);
        (await EmbeddingsAsync()).Should().BeEmpty();
    }

    [Fact]
    public async Task Given_NearDuplicateActiveListingOfTheSeller_When_CheckingDuplicates_Then_ReturnsIt()
    {
        // Arrange: both texts are laptops for the fake embedder, so their similarity is 1.
        var draft = Draft();
        var duplicate = Active("Laptop Dell Latitude, ca nou", CreatedAt.AddHours(1), description: "16GB RAM.");
        await SeedAsync(draft, duplicate);
        await using var app = WithEmbedder();
        using var client = LoggedInClient(app, SellerId);

        // Act
        var response = await client.GetAsync(Url(draft.Id));

        // Assert
        var body = await ReadOkAsync(response);
        body.Checked.Should().BeTrue();
        body.Items.Should().ContainSingle();
        body.Items[0].Should().BeEquivalentTo(new DuplicateListingItem(
            duplicate.Id, duplicate.Title, ListingStatus.Active, 1200m, duplicate.CreatedAt, duplicate.ExpiresAt, 1.0));

        // The draft and the candidate were both embedded on the fly; nothing was saved.
        _embedder.ListingCalls.Should().Be(2);
        await DraftIsUnchangedAsync(draft.Id);
        (await EmbeddingsAsync()).Should().BeEmpty();
    }

    [Fact]
    public async Task Given_IdenticalListingOfAnotherSeller_When_CheckingDuplicates_Then_ItIsNotReturned()
    {
        // Arrange
        var draft = Draft();
        var otherSellers = Active(DraftTitle, CreatedAt.AddHours(1), OtherSellerId, DraftDescription);
        await SeedAsync(draft, otherSellers);
        await using var app = WithEmbedder();
        using var client = LoggedInClient(app, SellerId);

        // Act
        var response = await client.GetAsync(Url(draft.Id));

        // Assert
        var body = await ReadOkAsync(response);
        body.Checked.Should().BeTrue();
        body.Items.Should().BeEmpty();

        // No candidate: the finder answers without embedding anything.
        _embedder.ListingCalls.Should().Be(0);
        (await ListingsAsync()).Should().HaveCount(2);
        await DraftIsUnchangedAsync(draft.Id);
    }

    [Theory]
    [InlineData(ListingStatus.Sold)]
    [InlineData(ListingStatus.Hidden)]
    [InlineData(ListingStatus.Draft)]
    public async Task Given_IdenticalListingOfTheSellerThatIsNotACandidate_When_CheckingDuplicates_Then_ItIsNotReturned(ListingStatus status)
    {
        // Arrange
        var draft = Draft();
        var other = SameTextInStatus(status);
        await SeedAsync(draft, other);
        await using var app = WithEmbedder();
        using var client = LoggedInClient(app, SellerId);

        // Act
        var response = await client.GetAsync(Url(draft.Id));

        // Assert
        var body = await ReadOkAsync(response);
        body.Checked.Should().BeTrue();
        body.Items.Should().BeEmpty();

        _embedder.ListingCalls.Should().Be(0);
        var saved = await QueryDbAsync(db => db.Set<Listing>().AsNoTracking().SingleAsync(l => l.Id == other.Id));
        saved.Status.Should().Be(status);
        await DraftIsUnchangedAsync(draft.Id);
    }

    [Theory]
    [InlineData(ListingStatus.Reserved)]
    [InlineData(ListingStatus.Expired)]
    public async Task Given_IdenticalReservedOrExpiredListingOfTheSeller_When_CheckingDuplicates_Then_ItIsReturned(ListingStatus status)
    {
        // Arrange
        var draft = Draft();
        var other = SameTextInStatus(status);
        await SeedAsync(draft, other);
        await using var app = WithEmbedder();
        using var client = LoggedInClient(app, SellerId);

        // Act
        var response = await client.GetAsync(Url(draft.Id));

        // Assert
        var body = await ReadOkAsync(response);
        body.Checked.Should().BeTrue();
        body.Items.Should().ContainSingle();
        body.Items[0].Id.Should().Be(other.Id);
        body.Items[0].Status.Should().Be(status);
        body.Items[0].Similarity.Should().Be(1.0);

        await DraftIsUnchangedAsync(draft.Id);
    }

    [Fact]
    public async Task Given_StoredVectorOfTheCurrentModelAndText_When_CheckingDuplicates_Then_ItIsReused()
    {
        // Arrange: the candidate's text is an umbrella, but its stored vector is a laptop's. Only a reused
        // vector makes it a duplicate of the laptop draft; a vector computed now would give similarity 0.
        var draft = Draft();
        var candidate = Active("Umbrela neagra", CreatedAt.AddHours(1));
        var row = StoredRow(candidate.Id, VectorOf(DraftTitle), FakeTextEmbedder.Name, ListingEmbedding.HashOf(candidate.Title, candidate.Description));
        await SeedAsync(draft, candidate, row);
        await using var app = WithEmbedder();
        using var client = LoggedInClient(app, SellerId);

        // Act
        var response = await client.GetAsync(Url(draft.Id));

        // Assert
        var body = await ReadOkAsync(response);
        body.Checked.Should().BeTrue();
        body.Items.Select(i => i.Id).Should().Equal(candidate.Id);
        body.Items[0].Similarity.Should().Be(1.0);

        // Only the draft was embedded.
        _embedder.ListingCalls.Should().Be(1);
        var saved = (await EmbeddingsAsync()).Single();
        saved.Model.Should().Be(FakeTextEmbedder.Name);
        saved.TextHash.Should().Be(row.TextHash);
        saved.Embedding.ToArray().Should().Equal(row.Embedding.ToArray());
    }

    [Fact]
    public async Task Given_StoredVectorOfAnOldText_When_CheckingDuplicates_Then_ItIsRecomputedAndNotSaved()
    {
        // Arrange: the seller changed the text from an umbrella to a laptop after the vector was stored.
        var draft = Draft();
        var candidate = Active("Laptop Lenovo ThinkPad", CreatedAt.AddHours(1));
        var row = StoredRow(candidate.Id, VectorOf("Umbrela neagra"), FakeTextEmbedder.Name, ListingEmbedding.HashOf("Umbrela neagra", null));
        await SeedAsync(draft, candidate, row);
        await using var app = WithEmbedder();
        using var client = LoggedInClient(app, SellerId);

        // Act
        var response = await client.GetAsync(Url(draft.Id));

        // Assert: the stored umbrella vector would give 0; the vector of the current text gives 1.
        var body = await ReadOkAsync(response);
        body.Checked.Should().BeTrue();
        body.Items.Select(i => i.Id).Should().Equal(candidate.Id);
        body.Items[0].Similarity.Should().Be(1.0);

        _embedder.ListingCalls.Should().Be(2);
        var saved = (await EmbeddingsAsync()).Single();
        saved.TextHash.Should().Be(row.TextHash);
        saved.Embedding.ToArray().Should().Equal(row.Embedding.ToArray());
        saved.IndexedAt.Should().Be(CreatedAt);
    }

    [Fact]
    public async Task Given_StoredVectorOfAnotherModel_When_CheckingDuplicates_Then_ItIsRecomputedAndNotSaved()
    {
        // Arrange: the hash matches the current text, but the vector was made by another model.
        var draft = Draft();
        var candidate = Active("Laptop Lenovo ThinkPad", CreatedAt.AddHours(1));
        var row = StoredRow(candidate.Id, VectorOf("Umbrela neagra"), "old-model", ListingEmbedding.HashOf(candidate.Title, candidate.Description));
        await SeedAsync(draft, candidate, row);
        await using var app = WithEmbedder();
        using var client = LoggedInClient(app, SellerId);

        // Act
        var response = await client.GetAsync(Url(draft.Id));

        // Assert
        var body = await ReadOkAsync(response);
        body.Checked.Should().BeTrue();
        body.Items.Select(i => i.Id).Should().Equal(candidate.Id);
        body.Items[0].Similarity.Should().Be(1.0);

        _embedder.ListingCalls.Should().Be(2);
        var saved = (await EmbeddingsAsync()).Single();
        saved.Model.Should().Be("old-model");
        saved.Embedding.ToArray().Should().Equal(row.Embedding.ToArray());
        saved.IndexedAt.Should().Be(CreatedAt);
    }

    [Fact]
    public async Task Given_MoreThanTenCandidatesWithoutVectors_When_CheckingDuplicates_Then_OnlyTheTenNewestAreComputed()
    {
        // Arrange: ten newer umbrellas and the two oldest listings are laptops; none has a stored vector.
        var draft = Draft();
        var umbrellas = Enumerable.Range(1, DuplicateListingFinder.MaxComputed)
            .Select(i => Active($"Umbrela neagra {i}", CreatedAt.AddHours(10 + i)))
            .ToList();
        var oldLaptops = new[] { Active("Laptop Lenovo ThinkPad", CreatedAt.AddHours(2)), Active("Laptop HP ProBook", CreatedAt.AddHours(1)) };
        await SeedAsync([draft, .. umbrellas, .. oldLaptops]);
        await using var app = WithEmbedder();
        using var client = LoggedInClient(app, SellerId);

        // Act
        var response = await client.GetAsync(Url(draft.Id));

        // Assert: the two laptops were skipped, so no duplicate is found.
        var body = await ReadOkAsync(response);
        body.Checked.Should().BeTrue();
        body.Items.Should().BeEmpty();

        _embedder.ListingCalls.Should().Be(1 + DuplicateListingFinder.MaxComputed);
        (await EmbeddingsAsync()).Should().BeEmpty();
    }

    [Fact]
    public async Task Given_MoreThanTenCandidatesAndOldOnesWithCurrentVectors_When_CheckingDuplicates_Then_StoredVectorsAreStillUsed()
    {
        // Arrange: the ten newest have no vector and use up the limit; the two oldest laptops have current vectors.
        var draft = Draft();
        var umbrellas = Enumerable.Range(1, DuplicateListingFinder.MaxComputed)
            .Select(i => Active($"Umbrela neagra {i}", CreatedAt.AddHours(10 + i)))
            .ToList();
        var lenovo = Active("Laptop Lenovo ThinkPad", CreatedAt.AddHours(2));
        var hp = Active("Laptop HP ProBook", CreatedAt.AddHours(1));
        var rows = new[] { lenovo, hp }
            .Select(l => StoredRow(l.Id, VectorOf(l.Title), FakeTextEmbedder.Name, ListingEmbedding.HashOf(l.Title, l.Description)))
            .ToList();
        await SeedAsync([draft, .. umbrellas, lenovo, hp, .. rows]);
        await using var app = WithEmbedder();
        using var client = LoggedInClient(app, SellerId);

        // Act
        var response = await client.GetAsync(Url(draft.Id));

        // Assert: same similarity, so the newest first.
        var body = await ReadOkAsync(response);
        body.Checked.Should().BeTrue();
        body.Items.Select(i => i.Id).Should().Equal(lenovo.Id, hp.Id);

        _embedder.ListingCalls.Should().Be(1 + DuplicateListingFinder.MaxComputed);
        (await EmbeddingsAsync()).Should().HaveCount(2);
    }

    [Fact]
    public async Task Given_EmbedderThrows_When_CheckingDuplicates_Then_Returns200NotCheckedAndLogsTheError()
    {
        // Arrange
        var draft = Draft();
        var duplicate = Active(DraftTitle, CreatedAt.AddHours(1), description: DraftDescription);
        await SeedAsync(draft, duplicate);
        _embedder.ThrowOnListing = true;
        await using var app = WithEmbedder();
        using var client = LoggedInClient(app, SellerId);

        // Act
        var response = await client.GetAsync(Url(draft.Id));

        // Assert
        var body = await ReadOkAsync(response);
        body.Checked.Should().BeFalse();
        body.Items.Should().BeEmpty();

        var error = _logs.Entries.Single(e => e.Category == FinderCategory && e.Level == LogLevel.Error);
        error.Message.Should().Be("Duplicate listing check failed; the seller publishes without a warning");
        error.Exception.Should().BeOfType<InvalidOperationException>();

        await DraftIsUnchangedAsync(draft.Id);
        (await EmbeddingsAsync()).Should().BeEmpty();
    }

    [Fact]
    public async Task Given_LowerThresholdInTheSettings_When_CheckingDuplicates_Then_ItIsUsed()
    {
        // Arrange: "laptop + casti" is half a laptop for the fake embedder: similarity 1/√2 ≈ 0.71 with the draft.
        var draft = Draft();
        var bundle = Active("Laptop si casti", CreatedAt.AddHours(1));
        await SeedAsync(draft, bundle);
        await using var app = WithEmbedder(("Ml:Duplicates:Threshold", "0.7"));
        using var client = LoggedInClient(app, SellerId);

        // Act
        var response = await client.GetAsync(Url(draft.Id));

        // Assert
        var body = await ReadOkAsync(response);
        body.Checked.Should().BeTrue();
        body.Items.Select(i => i.Id).Should().Equal(bundle.Id);
        body.Items[0].Similarity.Should().Be(0.71);

        await DraftIsUnchangedAsync(draft.Id);
    }

    [Fact]
    public async Task Given_DefaultThreshold_When_CheckingAListingBelowIt_Then_ItIsNotReturned()
    {
        // Arrange: the same 0.71 pair as above, under the threshold of appsettings.json.
        var draft = Draft();
        var bundle = Active("Laptop si casti", CreatedAt.AddHours(1));
        await SeedAsync(draft, bundle);
        await using var app = WithEmbedder();
        using var client = LoggedInClient(app, SellerId);
        var threshold = app.Services.GetRequiredService<IOptions<DuplicateListingOptions>>().Value.Threshold;

        // Act
        var response = await client.GetAsync(Url(draft.Id));

        // Assert
        threshold.Should().BeGreaterThan(0.71, "the pair must be under the configured threshold");
        var body = await ReadOkAsync(response);
        body.Checked.Should().BeTrue();
        body.Items.Should().BeEmpty();

        _embedder.ListingCalls.Should().Be(2);
        await DraftIsUnchangedAsync(draft.Id);
    }

    [Theory]
    [InlineData("1.5")]
    [InlineData("-0.1")]
    public async Task Given_ThresholdOutsideZeroToOne_When_StartingTheApp_Then_ThrowsOptionsValidationException(string value)
    {
        // Arrange
        await using var invalid = Factory.WithWebHostBuilder(b => b.UseSetting("Ml:Duplicates:Threshold", value));

        // Act
        Action act = () => invalid.CreateClient();

        // Assert
        act.Should().Throw<OptionsValidationException>()
            .WithMessage("*Ml:Duplicates:Threshold must be between 0 and 1.*");

        (await ListingsAsync()).Should().BeEmpty();
    }

    [Fact]
    public async Task Given_DuplicateWasFound_When_SellerPublishesTheDraft_Then_PublishWorksAsBefore()
    {
        // Arrange: the check finds the duplicate, the seller publishes anyway.
        var draft = Draft();
        var duplicate = Active(DraftTitle, CreatedAt.AddHours(1), description: DraftDescription);
        await SeedAsync(draft, duplicate);
        await using var app = WithEmbedder();
        using var client = LoggedInClient(app, SellerId);
        var check = await ReadOkAsync(await client.GetAsync(Url(draft.Id)));
        check.Items.Select(i => i.Id).Should().Equal(duplicate.Id);

        // Act
        var response = await client.PostAsync($"/api/v1/listings/{draft.Id}/publish", content: null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await response.Content.ReadAsStringAsync()).Should().BeEmpty();

        var published = await QueryDbAsync(db => db.Set<Listing>().AsNoTracking().SingleAsync(l => l.Id == draft.Id));
        published.Status.Should().Be(ListingStatus.Active);
        published.Version.Should().Be(2);
        published.ExpiresAt.Should().NotBeNull();

        var old = await QueryDbAsync(db => db.Set<Listing>().AsNoTracking().SingleAsync(l => l.Id == duplicate.Id));
        old.Status.Should().Be(ListingStatus.Active);
        old.Version.Should().Be(duplicate.Version);
    }
}
