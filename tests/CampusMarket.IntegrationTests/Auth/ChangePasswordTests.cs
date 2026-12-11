using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Features.Auth.ChangePassword;
using CampusMarket.Api.Features.Auth.Login;
using CampusMarket.Api.Features.Auth.Refresh;
using CampusMarket.Api.Features.Members.GetMyProfile;
using CampusMarket.Api.Infrastructure.Auth;
using CampusMarket.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace CampusMarket.IntegrationTests.Auth;

public sealed class ChangePasswordTests : IntegrationTestBase
{
    private const string Email = "ana@student.ro";
    private const string OldPassword = "secret12";
    private const string NewPassword = "new-secret34";
    private const string ChangePasswordUrl = "/api/v1/auth/change-password";
    private const string LoginUrl = "/api/v1/auth/login";
    private const string RefreshUrl = "/api/v1/auth/refresh";
    private const string OtherEmail = "ion@student.ro";
    private const string OtherPlainToken = "other-refresh-token";
    private static readonly DateTimeOffset CreatedAt = new(2026, 10, 1, 9, 0, 0, TimeSpan.Zero);
    private static readonly AspNetPasswordHasher Hasher = new();

    private static Member BuildMemberWithPassword(string email, string password) =>
        Member.Register("Ana Popescu", email, Hasher.Hash(password), CreatedAt).Value;

    private Task<Member> LoadMemberAsync(Guid id) =>
        QueryDbAsync(db => db.Set<Member>().AsNoTracking().SingleAsync(m => m.Id == id));

    private Task<List<RefreshToken>> LoadTokensAsync(Guid memberId) =>
        QueryDbAsync(db => db.Set<RefreshToken>().AsNoTracking().Where(t => t.MemberId == memberId).ToListAsync());

    private Task<RefreshToken> LoadTokenAsync(Guid id) =>
        QueryDbAsync(db => db.Set<RefreshToken>().AsNoTracking().SingleAsync(t => t.Id == id));

    // The two tokens of a one-step login (a Student without 2FA always gets both).
    private sealed record Session(string Token, string RefreshToken);

    // Arrange: a real session (login through the API), so the refresh token is a real one.
    private async Task<Session> LoginAsync(string password)
    {
        var response = await Client.PostAsJsonAsync(LoginUrl, new LoginRequest(Email, password), Json);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = (await response.Content.ReadFromJsonAsync<LoginResponse>(Json))!;
        return new Session(
            body.Token ?? throw new InvalidOperationException("The login returned no access token."),
            body.RefreshToken ?? throw new InvalidOperationException("The login returned no refresh token."));
    }

    private void UseAccessToken(string token) =>
        Client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

    // Arrange: the member, another member with an active refresh token, and two sessions of the member.
    private async Task<(Member Member, RefreshToken OtherToken, Session[] Sessions)> SeedTwoSessionsAsync()
    {
        var member = BuildMemberWithPassword(Email, OldPassword);
        var other = BuildMemberWithPassword(OtherEmail, OldPassword);
        var otherToken = RefreshToken.Create(other.Id, OtherPlainToken, DateTimeOffset.UtcNow);
        await SeedAsync(member, other, otherToken);
        var sessions = new[] { await LoginAsync(OldPassword), await LoginAsync(OldPassword) };
        return (member, otherToken, sessions);
    }

    private async Task ChangePasswordWithFirstSessionAsync(Session[] sessions)
    {
        UseAccessToken(sessions[0].Token);
        var change = await Client.PostAsJsonAsync(
            ChangePasswordUrl, new ChangePasswordRequest(OldPassword, NewPassword, NewPassword), Json);
        change.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Given_ValidRequest_When_ChangingPassword_Then_Returns204AndStoresNewHash()
    {
        // Arrange
        var member = BuildMemberWithPassword(Email, OldPassword);
        await SeedAsync(member);
        AuthenticateAs(member.Id);
        var request = new ChangePasswordRequest(OldPassword, NewPassword, NewPassword);

        // Act
        var response = await Client.PostAsJsonAsync(ChangePasswordUrl, request, Json);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await response.Content.ReadAsStringAsync()).Should().BeEmpty();

        var saved = await LoadMemberAsync(member.Id);
        Hasher.Verify(saved.PasswordHash!, NewPassword).Should().BeTrue();
        Hasher.Verify(saved.PasswordHash!, OldPassword).Should().BeFalse();
    }

    [Fact]
    public async Task Given_ChangedPassword_When_LoggingInWithNewPassword_Then_Returns200WithToken()
    {
        // Arrange
        var member = BuildMemberWithPassword(Email, OldPassword);
        await SeedAsync(member);
        AuthenticateAs(member.Id);
        var change = await Client.PostAsJsonAsync(
            ChangePasswordUrl, new ChangePasswordRequest(OldPassword, NewPassword, NewPassword), Json);
        change.StatusCode.Should().Be(HttpStatusCode.NoContent);
        var request = new LoginRequest(Email, NewPassword);

        // Act
        var response = await Client.PostAsJsonAsync("/api/v1/auth/login", request, Json);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<LoginResponse>(Json);
        body!.Token.Should().NotBeNullOrWhiteSpace();

        var saved = await LoadMemberAsync(member.Id);
        Hasher.Verify(saved.PasswordHash!, NewPassword).Should().BeTrue();
    }

    [Fact]
    public async Task Given_ChangedPassword_When_LoggingInWithOldPassword_Then_Returns401()
    {
        // Arrange
        var member = BuildMemberWithPassword(Email, OldPassword);
        await SeedAsync(member);
        AuthenticateAs(member.Id);
        var change = await Client.PostAsJsonAsync(
            ChangePasswordUrl, new ChangePasswordRequest(OldPassword, NewPassword, NewPassword), Json);
        change.StatusCode.Should().Be(HttpStatusCode.NoContent);
        var request = new LoginRequest(Email, OldPassword);

        // Act
        var response = await Client.PostAsJsonAsync("/api/v1/auth/login", request, Json);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var error = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        error!.Code.Should().Be("Auth.InvalidCredentials");
        error.Status.Should().Be((int)HttpStatusCode.Unauthorized);

        var saved = await LoadMemberAsync(member.Id);
        Hasher.Verify(saved.PasswordHash!, OldPassword).Should().BeFalse();
    }

    [Fact]
    public async Task Given_WrongCurrentPassword_When_ChangingPassword_Then_Returns400AndKeepsHash()
    {
        // Arrange
        var member = BuildMemberWithPassword(Email, OldPassword);
        await SeedAsync(member);
        AuthenticateAs(member.Id);
        var request = new ChangePasswordRequest("wrong-password", NewPassword, NewPassword);

        // Act
        var response = await Client.PostAsJsonAsync(ChangePasswordUrl, request, Json);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var error = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        error!.Code.Should().Be("Auth.InvalidCredentials");
        error.Status.Should().Be((int)HttpStatusCode.BadRequest);

        var saved = await LoadMemberAsync(member.Id);
        saved.PasswordHash.Should().Be(member.PasswordHash);
        Hasher.Verify(saved.PasswordHash!, OldPassword).Should().BeTrue();
    }

    [Fact]
    public async Task Given_NewPasswordOfSevenCharacters_When_ChangingPassword_Then_Returns400AndKeepsHash()
    {
        // Arrange
        var member = BuildMemberWithPassword(Email, OldPassword);
        await SeedAsync(member);
        AuthenticateAs(member.Id);
        var request = new ChangePasswordRequest(OldPassword, "short12", "short12");

        // Act
        var response = await Client.PostAsJsonAsync(ChangePasswordUrl, request, Json);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var error = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        error!.Code.Should().Be("Auth.WeakPassword");
        error.Status.Should().Be((int)HttpStatusCode.BadRequest);

        var saved = await LoadMemberAsync(member.Id);
        saved.PasswordHash.Should().Be(member.PasswordHash);
        Hasher.Verify(saved.PasswordHash!, OldPassword).Should().BeTrue();
    }

    [Fact]
    public async Task Given_DifferentConfirmation_When_ChangingPassword_Then_Returns400AndKeepsHash()
    {
        // Arrange
        var member = BuildMemberWithPassword(Email, OldPassword);
        await SeedAsync(member);
        AuthenticateAs(member.Id);
        var request = new ChangePasswordRequest(OldPassword, NewPassword, "other-secret56");

        // Act
        var response = await Client.PostAsJsonAsync(ChangePasswordUrl, request, Json);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var error = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        error!.Code.Should().Be("Auth.PasswordsDoNotMatch");
        error.Status.Should().Be((int)HttpStatusCode.BadRequest);

        var saved = await LoadMemberAsync(member.Id);
        saved.PasswordHash.Should().Be(member.PasswordHash);
        Hasher.Verify(saved.PasswordHash!, OldPassword).Should().BeTrue();
    }

    [Fact]
    public async Task Given_TokenOfUnknownMember_When_ChangingPassword_Then_Returns404()
    {
        // Arrange
        var member = BuildMemberWithPassword(Email, OldPassword);
        await SeedAsync(member);
        AuthenticateAs(Guid.NewGuid());
        var request = new ChangePasswordRequest(OldPassword, NewPassword, NewPassword);

        // Act
        var response = await Client.PostAsJsonAsync(ChangePasswordUrl, request, Json);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);

        var error = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        error!.Code.Should().Be("Member.NotFound");
        error.Status.Should().Be((int)HttpStatusCode.NotFound);

        var saved = await LoadMemberAsync(member.Id);
        saved.PasswordHash.Should().Be(member.PasswordHash);
    }

    [Fact]
    public async Task Given_NoToken_When_ChangingPassword_Then_Returns401AndKeepsMember()
    {
        // Arrange
        var member = BuildMemberWithPassword(Email, OldPassword);
        await SeedAsync(member);
        var request = new ChangePasswordRequest(OldPassword, NewPassword, NewPassword);

        // Act
        var response = await Client.PostAsJsonAsync(ChangePasswordUrl, request, Json);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");

        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem!.Status.Should().Be((int)HttpStatusCode.Unauthorized);
        problem.Code.Should().Be("Auth.Unauthorized");
        problem.Instance.Should().Be(ChangePasswordUrl);
        problem.TraceId.Should().NotBeEmpty();

        var saved = await LoadMemberAsync(member.Id);
        saved.Name.Should().Be(member.Name);
        saved.Email.Value.Should().Be(member.Email.Value);
        saved.PasswordHash.Should().Be(member.PasswordHash);
    }

    [Fact]
    public async Task Given_TwoSessions_When_ChangingPassword_Then_Returns204AndRevokesEveryRefreshTokenOfMember()
    {
        // Arrange
        var (member, otherToken, sessions) = await SeedTwoSessionsAsync();
        UseAccessToken(sessions[0].Token);
        var request = new ChangePasswordRequest(OldPassword, NewPassword, NewPassword);

        // Act
        var response = await Client.PostAsJsonAsync(ChangePasswordUrl, request, Json);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await response.Content.ReadAsStringAsync()).Should().BeEmpty();

        var tokens = await LoadTokensAsync(member.Id);
        tokens.Select(t => t.TokenHash).Should().BeEquivalentTo(
            sessions.Select(s => RefreshToken.Hash(s.RefreshToken)));
        tokens.Should().OnlyContain(t => t.RevokedAt != null);

        var savedOther = await LoadTokenAsync(otherToken.Id);
        savedOther.RevokedAt.Should().BeNull();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public async Task Given_ChangedPassword_When_RefreshingWithTokenOfEitherSession_Then_Returns401(int session)
    {
        // Arrange
        var (member, otherToken, sessions) = await SeedTwoSessionsAsync();
        await ChangePasswordWithFirstSessionAsync(sessions);
        var request = new RefreshRequest(sessions[session].RefreshToken);

        // Act
        var response = await Client.PostAsJsonAsync(RefreshUrl, request, Json);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var error = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        error!.Code.Should().Be("Auth.InvalidRefreshToken");
        error.Status.Should().Be((int)HttpStatusCode.Unauthorized);

        var tokens = await LoadTokensAsync(member.Id);
        tokens.Should().HaveCount(2);
        tokens.Should().OnlyContain(t => t.RevokedAt != null);

        var savedOther = await LoadTokenAsync(otherToken.Id);
        savedOther.RevokedAt.Should().BeNull();
    }

    [Fact]
    public async Task Given_ChangedPassword_When_UsingSameAccessToken_Then_ItStillWorksUntilItExpires()
    {
        // Arrange
        var (member, _, sessions) = await SeedTwoSessionsAsync();
        await ChangePasswordWithFirstSessionAsync(sessions);

        // Act
        var response = await Client.GetAsync("/api/v1/members/me");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<GetMyProfileResponse>(Json);
        body!.Id.Should().Be(member.Id);
        body.Email.Should().Be(Email);

        var tokens = await LoadTokensAsync(member.Id);
        tokens.Should().HaveCount(2);
        tokens.Should().OnlyContain(t => t.RevokedAt != null);
    }

    [Fact]
    public async Task Given_ChangedPasswordAndNewLogin_When_RefreshingWithNewToken_Then_Returns200()
    {
        // Arrange
        var (member, _, sessions) = await SeedTwoSessionsAsync();
        await ChangePasswordWithFirstSessionAsync(sessions);
        var newSession = await LoginAsync(NewPassword);
        newSession.RefreshToken.Should().NotBeNullOrWhiteSpace();
        var request = new RefreshRequest(newSession.RefreshToken);

        // Act
        var response = await Client.PostAsJsonAsync(RefreshUrl, request, Json);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<RefreshResponse>(Json);
        body!.Token.Should().NotBeNullOrWhiteSpace();
        body.RefreshToken.Should().NotBe(newSession.RefreshToken);

        var tokens = await LoadTokensAsync(member.Id);
        tokens.Should().HaveCount(4);
        tokens.Single(t => t.TokenHash == RefreshToken.Hash(newSession.RefreshToken))
            .RevokedAt.Should().NotBeNull();
        tokens.Where(t => t.RevokedAt == null).Select(t => t.TokenHash)
            .Should().Equal(RefreshToken.Hash(body.RefreshToken));
    }

    [Fact]
    public async Task Given_WrongCurrentPasswordAndTwoSessions_When_ChangingPassword_Then_RevokesNoRefreshToken()
    {
        // Arrange
        var (member, otherToken, sessions) = await SeedTwoSessionsAsync();
        UseAccessToken(sessions[0].Token);
        var request = new ChangePasswordRequest("wrong-password", NewPassword, NewPassword);

        // Act
        var response = await Client.PostAsJsonAsync(ChangePasswordUrl, request, Json);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var error = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        error!.Code.Should().Be("Auth.InvalidCredentials");
        error.Status.Should().Be((int)HttpStatusCode.BadRequest);

        var tokens = await LoadTokensAsync(member.Id);
        tokens.Should().HaveCount(2);
        tokens.Should().OnlyContain(t => t.RevokedAt == null);

        var savedOther = await LoadTokenAsync(otherToken.Id);
        savedOther.RevokedAt.Should().BeNull();

        var saved = await LoadMemberAsync(member.Id);
        Hasher.Verify(saved.PasswordHash!, OldPassword).Should().BeTrue();
    }
}
