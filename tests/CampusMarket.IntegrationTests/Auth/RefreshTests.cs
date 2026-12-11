using System.Net;
using System.Net.Http.Json;
using CampusMarket.Api.Common.Http;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Features.Auth.Login;
using CampusMarket.Api.Features.Auth.Refresh;
using CampusMarket.Api.Infrastructure.Auth;
using CampusMarket.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace CampusMarket.IntegrationTests.Auth;

public sealed class RefreshTests : IntegrationTestBase
{
    private const string RefreshUrl = "/api/v1/auth/refresh";
    private const string PlainToken = "plain-refresh-token";
    private static readonly DateTimeOffset CreatedAt = new(2026, 10, 1, 9, 0, 0, TimeSpan.Zero);

    private readonly AdjustableTimeProvider _clock = new();

    // A copy of the API whose clock the test moves: the grace window after a rotation ends without waiting.
    private WebApplicationFactory<Program> ClockedApi() =>
        Factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(_clock);
        }));

    private static Member BuildMemberWithPassword(string email, string password)
    {
        var hasher = new AspNetPasswordHasher();
        return Member.Register("Ana Popescu", email, hasher.Hash(password), CreatedAt).Value;
    }

    [Fact]
    public async Task Given_ActiveToken_When_Refreshing_Then_Returns200AndRotatesToken()
    {
        // Arrange
        var member = BuildMemberWithPassword("ana@student.ro", "secret12");
        var token = RefreshToken.Create(member.Id, PlainToken, DateTimeOffset.UtcNow);
        await SeedAsync(member, token);
        var before = DateTimeOffset.UtcNow;

        // Act
        var response = await Client.PostAuthAsync(RefreshUrl, PlainToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<RefreshResponse>(Json);
        body!.Token.Should().NotBeNullOrWhiteSpace();
        var newToken = response.ShouldSetRefreshCookie();
        newToken.Should().NotBe(PlainToken);
        await response.ShouldNotExposeAsync(newToken);
        body.ExpiresAt.Should().BeOnOrAfter(before.AddMinutes(15))
            .And.BeOnOrBefore(DateTimeOffset.UtcNow.AddMinutes(15));

        var tokens = await QueryDbAsync(db => db.Set<RefreshToken>().AsNoTracking()
            .Where(t => t.MemberId == member.Id).ToListAsync());
        tokens.Should().HaveCount(2);

        var old = tokens.Single(t => t.Id == token.Id);
        old.RevokedAt.Should().NotBeNull();

        var created = tokens.Single(t => t.Id != token.Id);
        created.TokenHash.Should().Be(RefreshToken.Hash(newToken));
        created.RevokedAt.Should().BeNull();
    }

    [Fact]
    public async Task Given_RevokedToken_When_Refreshing_Then_Returns401()
    {
        // Arrange
        var member = BuildMemberWithPassword("ana@student.ro", "secret12");
        var token = RefreshToken.Create(member.Id, PlainToken, DateTimeOffset.UtcNow);
        token.Revoke(DateTimeOffset.UtcNow);
        await SeedAsync(member, token);

        // Act
        var response = await Client.PostAuthAsync(RefreshUrl, PlainToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        response.FindRefreshCookie().Should().BeNull();

        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var error = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        error!.Code.Should().Be("Auth.InvalidRefreshToken");
        error.Status.Should().Be((int)HttpStatusCode.Unauthorized);

        var saved = await QueryDbAsync(db => db.Set<RefreshToken>().AsNoTracking().SingleAsync());
        saved.Id.Should().Be(token.Id);
        saved.TokenHash.Should().Be(token.TokenHash);
        saved.RevokedAt.Should().Be(token.RevokedAt.ToMicroseconds());
        saved.ExpiresAt.Should().Be(token.ExpiresAt.ToMicroseconds());
    }

    // The first refresh goes through the API, so the rotation timestamps are the ones PostgreSQL really stores.
    private static async Task<string> RotateAsync(HttpClient client, string refreshToken)
    {
        var response = await client.PostAuthAsync(RefreshUrl, refreshToken);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return response.ShouldSetRefreshCookie();
    }

    [Fact]
    public async Task Given_RotatedToken_When_PresentedAgain_Then_Returns401AndRevokesOnlyThatMembersSessions()
    {
        // Arrange
        var member = BuildMemberWithPassword("ana@student.ro", "secret12");
        var other = BuildMemberWithPassword("ion@student.ro", "secret12");
        var token = RefreshToken.Create(member.Id, PlainToken, DateTimeOffset.UtcNow);
        var otherDevice = RefreshToken.Create(member.Id, "other-device-token", DateTimeOffset.UtcNow);
        var otherMembers = RefreshToken.Create(other.Id, "other-member-token", DateTimeOffset.UtcNow);
        await SeedAsync(member, other, token, otherDevice, otherMembers);
        await using var api = ClockedApi();
        using var client = api.CreateCookielessClient();
        await RotateAsync(client, PlainToken);
        _clock.Advance(RefreshToken.ReuseGracePeriod);

        // Act
        var response = await client.PostAuthAsync(RefreshUrl, PlainToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        var error = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        error!.Code.Should().Be("Auth.InvalidRefreshToken");

        var tokens = await QueryDbAsync(db => db.Set<RefreshToken>().AsNoTracking().ToListAsync());
        tokens.Where(t => t.MemberId == member.Id).Should().HaveCount(3).And.OnlyContain(t => t.RevokedAt != null);
        tokens.Single(t => t.MemberId == other.Id).RevokedAt.Should().BeNull();
    }

    [Fact]
    public async Task Given_RotatedToken_When_PresentedAgainWithinTheGracePeriod_Then_Returns401AndKeepsTheSessions()
    {
        // Arrange
        var member = BuildMemberWithPassword("ana@student.ro", "secret12");
        var token = RefreshToken.Create(member.Id, PlainToken, DateTimeOffset.UtcNow);
        var otherDevice = RefreshToken.Create(member.Id, "other-device-token", DateTimeOffset.UtcNow);
        await SeedAsync(member, token, otherDevice);
        await using var api = ClockedApi();
        using var client = api.CreateCookielessClient();
        var rotated = await RotateAsync(client, PlainToken);
        _clock.Advance(RefreshToken.ReuseGracePeriod - TimeSpan.FromSeconds(10));

        // Act
        var response = await client.PostAuthAsync(RefreshUrl, PlainToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        var error = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        error!.Code.Should().Be("Auth.InvalidRefreshToken");

        var tokens = await QueryDbAsync(db => db.Set<RefreshToken>().AsNoTracking().ToListAsync());
        tokens.Should().HaveCount(3);
        tokens.Single(t => t.Id == token.Id).RevokedAt.Should().NotBeNull();
        tokens.Single(t => t.Id == otherDevice.Id).RevokedAt.Should().BeNull();
        tokens.Single(t => t.TokenHash == RefreshToken.Hash(rotated)).RevokedAt.Should().BeNull();
    }

    // Two tabs (or a retry) with the same cookie at the same moment: one rotation wins, the others get the 401.
    [Fact]
    public async Task Given_TheSameCookie_When_RefreshingConcurrently_Then_ExactlyOneSucceeds()
    {
        // Arrange
        const int requests = 8;
        var member = BuildMemberWithPassword("ana@student.ro", "secret12");
        var token = RefreshToken.Create(member.Id, PlainToken, DateTimeOffset.UtcNow);
        await SeedAsync(member, token);
        using var client = Factory.CreateCookielessClient();
        using var start = new ManualResetEventSlim(false);

        // Act
        var calls = Enumerable.Range(0, requests).Select(_ => Task.Run(async () =>
        {
            start.Wait();
            return await client.PostAuthAsync(RefreshUrl, PlainToken);
        })).ToList();
        start.Set();
        var responses = await Task.WhenAll(calls);

        // Assert
        responses.Count(r => r.StatusCode == HttpStatusCode.OK).Should().Be(1);
        var losers = responses.Where(r => r.StatusCode != HttpStatusCode.OK).ToList();
        losers.Should().HaveCount(requests - 1).And.OnlyContain(r => r.StatusCode == HttpStatusCode.Unauthorized);
        foreach (var loser in losers)
        {
            loser.FindRefreshCookie().Should().BeNull();
            var error = await loser.Content.ReadFromJsonAsync<ProblemResponse>(Json);
            error!.Code.Should().Be("Auth.InvalidRefreshToken");
        }

        var tokens = await QueryDbAsync(db => db.Set<RefreshToken>().AsNoTracking().ToListAsync());
        tokens.Should().HaveCount(2);
        tokens.Single(t => t.Id == token.Id).RevokedAt.Should().NotBeNull();
        tokens.Single(t => t.Id != token.Id).RevokedAt.Should().BeNull();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Given_ReuseWasDetected_When_RefreshingAnotherSession_Then_Returns401(bool rotatedSession)
    {
        // Arrange
        var member = BuildMemberWithPassword("ana@student.ro", "secret12");
        var token = RefreshToken.Create(member.Id, PlainToken, DateTimeOffset.UtcNow);
        var otherDevice = RefreshToken.Create(member.Id, "other-device-token", DateTimeOffset.UtcNow);
        await SeedAsync(member, token, otherDevice);
        await using var api = ClockedApi();
        using var client = api.CreateCookielessClient();
        var rotated = await RotateAsync(client, PlainToken);
        _clock.Advance(RefreshToken.ReuseGracePeriod);
        var reuse = await client.PostAuthAsync(RefreshUrl, PlainToken);
        reuse.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        // Act
        var response = await client.PostAuthAsync(RefreshUrl, rotatedSession ? rotated : "other-device-token");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        var error = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        error!.Code.Should().Be("Auth.InvalidRefreshToken");

        var count = await QueryDbAsync(db => db.Set<RefreshToken>().CountAsync());
        count.Should().Be(3);
    }

    [Fact]
    public async Task Given_LoggedOutToken_When_Refreshing_Then_Returns401AndKeepsTheOtherSessions()
    {
        // Arrange
        var member = BuildMemberWithPassword("ana@student.ro", "secret12");
        var token = RefreshToken.Create(member.Id, PlainToken, DateTimeOffset.UtcNow);
        var otherDevice = RefreshToken.Create(member.Id, "other-device-token", DateTimeOffset.UtcNow);
        await SeedAsync(member, token, otherDevice);
        using var client = Factory.CreateCookielessClient();
        var logout = await client.PostAuthAsync("/api/v1/auth/logout", PlainToken);
        logout.StatusCode.Should().Be(HttpStatusCode.NoContent);

        // Act
        var response = await client.PostAuthAsync(RefreshUrl, PlainToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        var error = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        error!.Code.Should().Be("Auth.InvalidRefreshToken");

        var saved = await QueryDbAsync(db => db.Set<RefreshToken>().AsNoTracking().SingleAsync(t => t.Id == otherDevice.Id));
        saved.RevokedAt.Should().BeNull();
    }

    [Fact]
    public async Task Given_ExpiredToken_When_Refreshing_Then_Returns401()
    {
        // Arrange
        var member = BuildMemberWithPassword("ana@student.ro", "secret12");
        var token = RefreshToken.Create(member.Id, PlainToken, DateTimeOffset.UtcNow.AddDays(-8));
        await SeedAsync(member, token);

        // Act
        var response = await Client.PostAuthAsync(RefreshUrl, PlainToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var error = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        error!.Code.Should().Be("Auth.InvalidRefreshToken");
        error.Status.Should().Be((int)HttpStatusCode.Unauthorized);

        var saved = await QueryDbAsync(db => db.Set<RefreshToken>().AsNoTracking().SingleAsync());
        saved.Id.Should().Be(token.Id);
        saved.RevokedAt.Should().BeNull();
    }

    [Fact]
    public async Task Given_UnknownToken_When_Refreshing_Then_Returns401()
    {
        // Arrange
        var member = BuildMemberWithPassword("ana@student.ro", "secret12");
        await SeedAsync(member);

        // Act
        var response = await Client.PostAuthAsync(RefreshUrl, "unknown-refresh-token");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var error = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        error!.Code.Should().Be("Auth.InvalidRefreshToken");
        error.Status.Should().Be((int)HttpStatusCode.Unauthorized);

        var count = await QueryDbAsync(db => db.Set<RefreshToken>().CountAsync());
        count.Should().Be(0);
    }

    [Fact]
    public async Task Given_EmptyToken_When_Refreshing_Then_Returns401()
    {
        // Act
        var response = await Client.PostAuthAsync(RefreshUrl, "");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var error = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        error!.Code.Should().Be("Auth.InvalidRefreshToken");
        error.Status.Should().Be((int)HttpStatusCode.Unauthorized);

        var count = await QueryDbAsync(db => db.Set<RefreshToken>().CountAsync());
        count.Should().Be(0);
    }

    [Fact]
    public async Task Given_TokenOfMissingMember_When_Refreshing_Then_Returns401AndDoesNotRevoke()
    {
        // Arrange
        var missingMemberId = Guid.NewGuid();
        var token = RefreshToken.Create(missingMemberId, PlainToken, DateTimeOffset.UtcNow);
        await SeedAsync(token);

        // Act
        var response = await Client.PostAuthAsync(RefreshUrl, PlainToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var error = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        error!.Code.Should().Be("Auth.InvalidRefreshToken");
        error.Status.Should().Be((int)HttpStatusCode.Unauthorized);

        var saved = await QueryDbAsync(db => db.Set<RefreshToken>().AsNoTracking().SingleAsync());
        saved.Id.Should().Be(token.Id);
        saved.RevokedAt.Should().BeNull();
    }

    [Fact]
    public async Task Given_NoCookie_When_Refreshing_Then_Returns401()
    {
        // Act
        var response = await Client.PostAuthAsync(RefreshUrl);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        var error = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        error!.Code.Should().Be("Auth.InvalidRefreshToken");
    }

    // CSRF guard: a form posted from another page cannot add the header.
    [Fact]
    public async Task Given_CookieWithoutTheGuardHeader_When_Refreshing_Then_Returns401AndKeepsTheToken()
    {
        // Arrange
        var member = BuildMemberWithPassword("ana@student.ro", "secret12");
        await SeedAsync(member, RefreshToken.Create(member.Id, PlainToken, DateTimeOffset.UtcNow));

        // Act
        var response = await Client.PostAuthAsync(RefreshUrl, PlainToken, guardHeader: false);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        var error = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        error!.Code.Should().Be("Auth.InvalidRefreshToken");
        response.FindRefreshCookie().Should().BeNull();
        var saved = await QueryDbAsync(db => db.Set<RefreshToken>().AsNoTracking().SingleAsync());
        saved.RevokedAt.Should().BeNull();
    }

    [Fact]
    public async Task Given_TokenOnlyInTheBody_When_Refreshing_Then_Returns401()
    {
        // Arrange
        var member = BuildMemberWithPassword("ana@student.ro", "secret12");
        await SeedAsync(member, RefreshToken.Create(member.Id, PlainToken, DateTimeOffset.UtcNow));
        using var request = new HttpRequestMessage(HttpMethod.Post, RefreshUrl)
        {
            Content = JsonContent.Create(new { refreshToken = PlainToken })
        };
        request.Headers.Add(RefreshTokenCookie.GuardHeader, "1");

        // Act
        var response = await Client.SendAsync(request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        var saved = await QueryDbAsync(db => db.Set<RefreshToken>().AsNoTracking().SingleAsync());
        saved.RevokedAt.Should().BeNull();
    }

    // The client keeps cookies like a browser: login, refresh, logout, with no token handled by the test.
    [Fact]
    public async Task Given_LoggedInClient_When_RefreshingAndLoggingOut_Then_TheCookieCarriesTheSession()
    {
        // Arrange
        await SeedAsync(BuildMemberWithPassword("ana@student.ro", "secret12"));
        var login = await Client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest("ana@student.ro", "secret12"), Json);
        login.StatusCode.Should().Be(HttpStatusCode.OK);

        // Act
        var first = await Client.PostAuthAsync(RefreshUrl);
        var second = await Client.PostAuthAsync(RefreshUrl);
        var logout = await Client.PostAuthAsync("/api/v1/auth/logout");
        var afterLogout = await Client.PostAuthAsync(RefreshUrl);

        // Assert
        first.StatusCode.Should().Be(HttpStatusCode.OK);
        second.StatusCode.Should().Be(HttpStatusCode.OK);
        logout.StatusCode.Should().Be(HttpStatusCode.NoContent);
        logout.ShouldClearRefreshCookie();
        afterLogout.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var tokens = await QueryDbAsync(db => db.Set<RefreshToken>().AsNoTracking().ToListAsync());
        tokens.Should().HaveCount(3).And.OnlyContain(t => t.RevokedAt != null);
    }

    [Fact]
    public async Task Given_Production_When_Refreshing_Then_TheCookieIsSecure()
    {
        // Arrange
        var member = BuildMemberWithPassword("ana@student.ro", "secret12");
        await SeedAsync(member, RefreshToken.Create(member.Id, PlainToken, DateTimeOffset.UtcNow));
        await using var production = Factory.WithWebHostBuilder(builder => builder.UseEnvironment("Production"));
        using var client = production.CreateCookielessClient();

        // Act
        var response = await client.PostAuthAsync(RefreshUrl, PlainToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.ShouldSetRefreshCookie(secure: true);
    }
}
