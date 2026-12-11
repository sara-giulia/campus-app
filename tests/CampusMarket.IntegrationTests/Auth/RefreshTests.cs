using System.Net;
using System.Net.Http.Json;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Features.Auth.Logout;
using CampusMarket.Api.Features.Auth.Refresh;
using CampusMarket.Api.Infrastructure.Auth;
using CampusMarket.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace CampusMarket.IntegrationTests.Auth;

public sealed class RefreshTests : IntegrationTestBase
{
    private const string PlainToken = "plain-refresh-token";
    private static readonly DateTimeOffset CreatedAt = new(2026, 10, 1, 9, 0, 0, TimeSpan.Zero);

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
        var request = new RefreshRequest(PlainToken);
        var before = DateTimeOffset.UtcNow;

        // Act
        var response = await Client.PostAsJsonAsync("/api/v1/auth/refresh", request, Json);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<RefreshResponse>(Json);
        body!.Token.Should().NotBeNullOrWhiteSpace();
        body.RefreshToken.Should().NotBeNullOrWhiteSpace();
        body.RefreshToken.Should().NotBe(PlainToken);
        body.ExpiresAt.Should().BeOnOrAfter(before.AddMinutes(15))
            .And.BeOnOrBefore(DateTimeOffset.UtcNow.AddMinutes(15));

        var tokens = await QueryDbAsync(db => db.Set<RefreshToken>().AsNoTracking()
            .Where(t => t.MemberId == member.Id).ToListAsync());
        tokens.Should().HaveCount(2);

        var old = tokens.Single(t => t.Id == token.Id);
        old.RevokedAt.Should().NotBeNull();

        var created = tokens.Single(t => t.Id != token.Id);
        created.TokenHash.Should().Be(RefreshToken.Hash(body.RefreshToken));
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
        var request = new RefreshRequest(PlainToken);

        // Act
        var response = await Client.PostAsJsonAsync("/api/v1/auth/refresh", request, Json);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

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
    private async Task<string> RotateAsync(string refreshToken)
    {
        var response = await Client.PostAsJsonAsync("/api/v1/auth/refresh", new RefreshRequest(refreshToken), Json);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<RefreshResponse>(Json))!.RefreshToken;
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
        await RotateAsync(PlainToken);

        // Act
        var response = await Client.PostAsJsonAsync("/api/v1/auth/refresh", new RefreshRequest(PlainToken), Json);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        var error = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        error!.Code.Should().Be("Auth.InvalidRefreshToken");

        var tokens = await QueryDbAsync(db => db.Set<RefreshToken>().AsNoTracking().ToListAsync());
        tokens.Where(t => t.MemberId == member.Id).Should().HaveCount(3).And.OnlyContain(t => t.RevokedAt != null);
        tokens.Single(t => t.MemberId == other.Id).RevokedAt.Should().BeNull();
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
        var rotated = await RotateAsync(PlainToken);
        var reuse = await Client.PostAsJsonAsync("/api/v1/auth/refresh", new RefreshRequest(PlainToken), Json);
        reuse.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        var request = new RefreshRequest(rotatedSession ? rotated : "other-device-token");

        // Act
        var response = await Client.PostAsJsonAsync("/api/v1/auth/refresh", request, Json);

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
        var logout = await Client.PostAsJsonAsync("/api/v1/auth/logout", new LogoutRequest(PlainToken), Json);
        logout.StatusCode.Should().Be(HttpStatusCode.NoContent);

        // Act
        var response = await Client.PostAsJsonAsync("/api/v1/auth/refresh", new RefreshRequest(PlainToken), Json);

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
        var request = new RefreshRequest(PlainToken);

        // Act
        var response = await Client.PostAsJsonAsync("/api/v1/auth/refresh", request, Json);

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
        var request = new RefreshRequest("unknown-refresh-token");

        // Act
        var response = await Client.PostAsJsonAsync("/api/v1/auth/refresh", request, Json);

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
        // Arrange
        var request = new RefreshRequest("");

        // Act
        var response = await Client.PostAsJsonAsync("/api/v1/auth/refresh", request, Json);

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
        var request = new RefreshRequest(PlainToken);

        // Act
        var response = await Client.PostAsJsonAsync("/api/v1/auth/refresh", request, Json);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var error = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        error!.Code.Should().Be("Auth.InvalidRefreshToken");
        error.Status.Should().Be((int)HttpStatusCode.Unauthorized);

        var saved = await QueryDbAsync(db => db.Set<RefreshToken>().AsNoTracking().SingleAsync());
        saved.Id.Should().Be(token.Id);
        saved.RevokedAt.Should().BeNull();
    }
}
