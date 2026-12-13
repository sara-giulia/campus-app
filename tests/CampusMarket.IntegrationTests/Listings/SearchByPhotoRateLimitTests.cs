using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using CampusMarket.Api.Common.Search;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Features.Auth.Login;
using CampusMarket.Api.Features.Listings.GetListings;
using CampusMarket.Api.Features.Listings.SearchByPhoto;
using CampusMarket.Api.Infrastructure.Auth;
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

// The "photo-search" rate limit of POST /listings/search/photo: RateLimiting:PhotoSearchPermitLimit (default 5)
// per minute per client IP, like the login limit. Every test starts its own copy of the API (a fresh limiter),
// with a fake image embedder (so a search that passes the limiter answers 200) and the X-Test-Remote-Ip filter.
public sealed class SearchByPhotoRateLimitTests : IntegrationTestBase
{
    private const string Url = "/api/v1/listings/search/photo";
    private const string FirstIp = "10.0.0.1";
    private const string SecondIp = "10.0.0.2";
    private static readonly DateTimeOffset CreatedAt = new(2026, 10, 1, 9, 0, 0, TimeSpan.Zero);
    private static readonly byte[] PngImage = TestImages.Png(40, 30);

    [Fact]
    public async Task Given_FivePhotoSearchesFromOneIp_When_SearchingASixthTime_Then_Returns429()
    {
        // Arrange
        var embedder = new FakeImageEmbedder();
        await using var app = WithPhotoSearchLimit(embedder);
        var client = app.CreateClient();
        var firstFive = await SearchManyTimesAsync(client, FirstIp, 5);
        firstFive.Should().HaveCount(5).And.OnlyContain(status => status == HttpStatusCode.OK);

        // Act
        var response = await client.SendAsync(PhotoSearchFrom(FirstIp));

        // Assert
        await AssertTooManyRequestsAsync(response, Url);
        embedder.Calls.Should().Be(5, "the rejected search never reaches the handler");

        var embeddings = await QueryDbAsync(db => db.Set<ListingPhotoEmbedding>().CountAsync());
        embeddings.Should().Be(0);
    }

    [Fact]
    public async Task Given_LimitReachedFromOneIp_When_SearchingFromAnotherIp_Then_Returns200()
    {
        // Arrange
        var embedder = new FakeImageEmbedder();
        await using var app = WithPhotoSearchLimit(embedder);
        var client = app.CreateClient();
        await SearchManyTimesAsync(client, FirstIp, 5);
        var limited = await client.SendAsync(PhotoSearchFrom(FirstIp));
        limited.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);

        // Act
        var response = await client.SendAsync(PhotoSearchFrom(SecondIp));

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<SearchByPhotoResponse>(Json);
        body!.VisualMatches.Should().BeEmpty();
        body.TitleMatches.Should().BeEmpty();
        embedder.Calls.Should().Be(6);

        var embeddings = await QueryDbAsync(db => db.Set<ListingPhotoEmbedding>().CountAsync());
        embeddings.Should().Be(0);
    }

    [Fact]
    public async Task Given_PermitLimitOfTwo_When_SearchingAThirdTime_Then_Returns429()
    {
        // Arrange
        var embedder = new FakeImageEmbedder();
        await using var app = WithPhotoSearchLimit(embedder, permitLimit: "2");
        var client = app.CreateClient();
        var firstTwo = await SearchManyTimesAsync(client, FirstIp, 2);
        firstTwo.Should().HaveCount(2).And.OnlyContain(status => status == HttpStatusCode.OK);

        // Act
        var response = await client.SendAsync(PhotoSearchFrom(FirstIp));

        // Assert
        await AssertTooManyRequestsAsync(response, Url);
        embedder.Calls.Should().Be(2);

        var embeddings = await QueryDbAsync(db => db.Set<ListingPhotoEmbedding>().CountAsync());
        embeddings.Should().Be(0);
    }

    [Fact]
    public async Task Given_PhotoSearchLimitReached_When_GettingListingsFromTheSameIp_Then_Returns200()
    {
        // Arrange
        var seller = Member.Create("Ana Popescu", "ana@student.ro", CreatedAt).Value;
        var listing = Listing.Create(new Listing.NewListing(seller.Id, "Manual POO", Category.Textbook, Condition.Good, 50m, CreatedAt)).Value;
        listing.Publish(DateTimeOffset.UtcNow.AddDays(30).ToMicroseconds());
        await SeedAsync(seller, listing);
        await using var app = WithPhotoSearchLimit(new FakeImageEmbedder());
        var client = app.CreateClient();
        await ExhaustPhotoSearchLimitAsync(client, FirstIp);
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/listings");
        request.Headers.Add(TestRemoteIpStartupFilter.HeaderName, FirstIp);

        // Act
        var response = await client.SendAsync(request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<GetListingsResponse>(Json);
        body!.TotalCount.Should().Be(1);
        body.Items.Select(i => i.Id).Should().Equal(listing.Id);

        var saved = await QueryDbAsync(db => db.Set<Listing>().AsNoTracking().SingleAsync());
        saved.Id.Should().Be(listing.Id);
        saved.Status.Should().Be(ListingStatus.Active);
    }

    [Fact]
    public async Task Given_PhotoSearchLimitReached_When_LoggingInFromTheSameIp_Then_Returns200()
    {
        // Arrange
        var member = Member.Register("Ana Popescu", "ana@student.ro", new AspNetPasswordHasher().Hash("secret12"), CreatedAt).Value;
        await SeedAsync(member);
        await using var app = WithPhotoSearchLimit(new FakeImageEmbedder());
        var client = app.CreateClient();
        await ExhaustPhotoSearchLimitAsync(client, FirstIp);

        // Act
        var response = await client.SendAsync(LoginFrom(FirstIp, new LoginRequest("ana@student.ro", "secret12")));

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<LoginResponse>(Json);
        body!.Token.Should().NotBeNullOrWhiteSpace();

        var tokens = await QueryDbAsync(db => db.Set<RefreshToken>().CountAsync(t => t.MemberId == member.Id));
        tokens.Should().Be(1);
    }

    [Fact]
    public async Task Given_LoginLimitReached_When_SearchingByPhotoFromTheSameIp_Then_Returns200()
    {
        // Arrange: five logins of an unknown email (no account is tracked or locked) use up the login limit.
        var embedder = new FakeImageEmbedder();
        await using var app = WithPhotoSearchLimit(embedder);
        var client = app.CreateClient();
        await ExhaustLoginLimitAsync(client, FirstIp);

        // Act
        var response = await client.SendAsync(PhotoSearchFrom(FirstIp));

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        embedder.Calls.Should().Be(1);

        var members = await QueryDbAsync(db => db.Set<Member>().CountAsync());
        members.Should().Be(0);
    }

    // A copy of the API with the fake image embedder, the X-Test-Remote-Ip filter and, when given, its own
    // RateLimiting:PhotoSearchPermitLimit (otherwise the default of 5: the test factory does not change it).
    private WebApplicationFactory<Program> WithPhotoSearchLimit(FakeImageEmbedder embedder, string? permitLimit = null) =>
        Factory.WithWebHostBuilder(builder =>
        {
            if (permitLimit is not null)
                builder.UseSetting("RateLimiting:PhotoSearchPermitLimit", permitLimit);

            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IImageEmbedder>();
                services.AddSingleton<IImageEmbedder>(embedder);
                services.AddSingleton<IStartupFilter, TestRemoteIpStartupFilter>();
            });
        });

    private static HttpRequestMessage PhotoSearchFrom(string ip)
    {
        var file = new ByteArrayContent(PngImage);
        file.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        var request = new HttpRequestMessage(HttpMethod.Post, Url)
        {
            Content = new MultipartFormDataContent { { file, "file", "photo.png" } }
        };
        request.Headers.Add(TestRemoteIpStartupFilter.HeaderName, ip);
        return request;
    }

    private static HttpRequestMessage LoginFrom(string ip, LoginRequest login)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/login")
        {
            Content = JsonContent.Create(login, options: Json)
        };
        request.Headers.Add(TestRemoteIpStartupFilter.HeaderName, ip);
        return request;
    }

    private static async Task<List<HttpStatusCode>> SearchManyTimesAsync(HttpClient client, string ip, int times)
    {
        var statuses = new List<HttpStatusCode>();
        for (var i = 0; i < times; i++)
        {
            using var response = await client.SendAsync(PhotoSearchFrom(ip));
            statuses.Add(response.StatusCode);
        }

        return statuses;
    }

    // Five searches, then a sixth that must already be 429, so the limit is surely used up.
    private static async Task ExhaustPhotoSearchLimitAsync(HttpClient client, string ip)
    {
        await SearchManyTimesAsync(client, ip, 5);
        using var limited = await client.SendAsync(PhotoSearchFrom(ip));
        limited.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
    }

    // Five logins, then a sixth that must already be 429 (the login limit is 5 in the test factory too).
    private static async Task ExhaustLoginLimitAsync(HttpClient client, string ip)
    {
        var login = new LoginRequest("ghost@student.ro", "wrong-password");
        for (var i = 0; i < 5; i++)
        {
            using var attempt = await client.SendAsync(LoginFrom(ip, login));
        }

        using var limited = await client.SendAsync(LoginFrom(ip, login));
        limited.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
    }

    private static async Task AssertTooManyRequestsAsync(HttpResponseMessage response, string instance)
    {
        response.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");

        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem!.Status.Should().Be((int)HttpStatusCode.TooManyRequests);
        problem.Code.Should().Be("Request.TooManyRequests");
        problem.Instance.Should().Be(instance);
        problem.TraceId.Should().NotBeEmpty();
    }
}
