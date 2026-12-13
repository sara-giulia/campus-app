using System.Net;
using System.Net.Http.Json;
using CampusMarket.Api.Common.Auth;
using CampusMarket.Api.Common.Email;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Features.Auth.GoogleSignIn;
using CampusMarket.Api.Features.Auth.Login;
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

public sealed class GoogleSignInTests : IntegrationTestBase
{
    private const string Email = "ada@student.ro";
    private const string Name = "Ada Lovelace";
    private const string GoogleSubject = "google-sub-abc";
    private const string Url = "/api/v1/auth/google";
    private static readonly DateTimeOffset CreatedAt = new(2026, 10, 1, 9, 0, 0, TimeSpan.Zero);
    private static readonly AspNetPasswordHasher Hasher = new();

    private static Member BuildStudent(bool twoFactorEnabled)
    {
        var member = Member.Register("Ada", Email, Hasher.Hash("secret12"), CreatedAt).Value;
        if (twoFactorEnabled) member.SetTwoFactorEnabled(true);
        return member;
    }

    private static Member BuildAdmin(string email = Email) =>
        Member.Register("Admin", email, Hasher.Hash("secret12"), CreatedAt, MemberRole.Admin).Value;

    private WebApplicationFactory<Program> WithFakes(FakeGoogleIdTokenVerifier verifier, RecordingEmailSender? emails = null) =>
        Factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IGoogleIdTokenVerifier>();
            services.AddSingleton<IGoogleIdTokenVerifier>(verifier);
            if (emails is null) return;
            services.RemoveAll<IEmailSender>();
            services.AddSingleton<IEmailSender>(emails);
        }));

    private WebApplicationFactory<Program> WithFakesAndRemoteIp(FakeGoogleIdTokenVerifier verifier) =>
        Factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IGoogleIdTokenVerifier>();
            services.AddSingleton<IGoogleIdTokenVerifier>(verifier);
            services.AddSingleton<IStartupFilter, TestRemoteIpStartupFilter>();
        }));

    [Fact]
    public async Task Given_NewUser_When_SigningInWithGoogle_Then_Returns200AndCreatesMember()
    {
        var verifier = new FakeGoogleIdTokenVerifier();
        verifier.ReturnPayload("google-token-new", GoogleSubject, "new.user@student.ro", "New User");
        using var client = WithFakes(verifier).CreateClient();

        var response = await client.PostAsJsonAsync(Url, new GoogleSignInRequest("google-token-new"), Json);

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<LoginResponse>(Json);
        body!.RequiresTwoFactor.Should().BeFalse();
        body.ChallengeId.Should().BeNull();
        body.Token.Should().NotBeNullOrWhiteSpace();
        var refreshToken = response.ShouldSetRefreshCookie();
        await response.ShouldNotExposeAsync(refreshToken);
        body.ExpiresAt.Should().NotBeNull();

        var member = await QueryDbAsync(db => db.Set<Member>().AsNoTracking().SingleAsync());
        member.Name.Should().Be("New User");
        member.Email.Value.Should().Be("new.user@student.ro");
        member.Role.Should().Be(MemberRole.Student);
        member.PasswordHash.Should().BeNull();

        var tokens = await QueryDbAsync(db => db.Set<RefreshToken>().AsNoTracking()
            .Where(t => t.MemberId == member.Id).ToListAsync());
        tokens.Should().ContainSingle();
        tokens[0].TokenHash.Should().Be(RefreshToken.Hash(refreshToken));
    }

    [Fact]
    public async Task Given_ExistingStudent_When_SigningInWithGoogle_Then_Returns200WithTokensAndDoesNotCreateMember()
    {
        var existing = BuildStudent(twoFactorEnabled: false);
        await SeedAsync(existing);
        var verifier = new FakeGoogleIdTokenVerifier();
        verifier.ReturnPayload("google-token-existing", GoogleSubject, Email, Name);
        using var client = WithFakes(verifier).CreateClient();

        var response = await client.PostAsJsonAsync(Url, new GoogleSignInRequest("google-token-existing"), Json);

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<LoginResponse>(Json);
        body!.RequiresTwoFactor.Should().BeFalse();
        body.Token.Should().NotBeNullOrWhiteSpace();
        var refreshToken = response.ShouldSetRefreshCookie();
        await response.ShouldNotExposeAsync(refreshToken);

        var memberCount = await QueryDbAsync(db => db.Set<Member>().CountAsync());
        memberCount.Should().Be(1);

        var tokens = await QueryDbAsync(db => db.Set<RefreshToken>().AsNoTracking().ToListAsync());
        tokens.Should().ContainSingle();
        tokens[0].MemberId.Should().Be(existing.Id);
        tokens[0].TokenHash.Should().Be(RefreshToken.Hash(refreshToken));
    }

    [Fact]
    public async Task Given_StudentWithTwoFactorEnabled_When_SigningInWithGoogle_Then_ReturnsChallengeAndSendsEmail()
    {
        var existing = BuildStudent(twoFactorEnabled: true);
        await SeedAsync(existing);
        var verifier = new FakeGoogleIdTokenVerifier();
        verifier.ReturnPayload("google-token-2fa", GoogleSubject, Email, Name);
        var emails = new RecordingEmailSender();
        using var client = WithFakes(verifier, emails).CreateClient();

        var response = await client.PostAsJsonAsync(Url, new GoogleSignInRequest("google-token-2fa"), Json);

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<LoginResponse>(Json);
        body!.RequiresTwoFactor.Should().BeTrue();
        body.ChallengeId.Should().NotBeNull().And.NotBe(Guid.Empty);
        body.Token.Should().BeNull();
        response.FindRefreshCookie().Should().BeNull();

        var challenges = await QueryDbAsync(db => db.Set<TwoFactorChallenge>().AsNoTracking().ToListAsync());
        challenges.Should().ContainSingle();
        challenges[0].Id.Should().Be(body.ChallengeId!.Value);
        challenges[0].MemberId.Should().Be(existing.Id);

        emails.Sent.Should().ContainSingle();
        var sent = emails.Sent.Single();
        sent.To.Should().Be(Email);
        sent.Subject.Should().Be("Your CampusMarket sign-in code");

        var tokens = await QueryDbAsync(db => db.Set<RefreshToken>().CountAsync());
        tokens.Should().Be(0);
    }

    [Fact]
    public async Task Given_AdminWithGoogleEmail_When_SigningInWithGoogle_Then_ReturnsChallengeEvenWithFlagOff()
    {
        var admin = BuildAdmin();
        admin.IsTwoFactorEnabled.Should().BeFalse();
        await SeedAsync(admin);
        var verifier = new FakeGoogleIdTokenVerifier();
        verifier.ReturnPayload("google-token-admin", GoogleSubject, Email, "Admin");
        var emails = new RecordingEmailSender();
        using var client = WithFakes(verifier, emails).CreateClient();

        var response = await client.PostAsJsonAsync(Url, new GoogleSignInRequest("google-token-admin"), Json);

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<LoginResponse>(Json);
        body!.RequiresTwoFactor.Should().BeTrue();
        body.ChallengeId.Should().NotBeNull();

        emails.Sent.Should().ContainSingle();

        var tokens = await QueryDbAsync(db => db.Set<RefreshToken>().CountAsync());
        tokens.Should().Be(0);
    }

    [Fact]
    public async Task Given_SuspendedMember_When_SigningInWithGoogle_Then_Returns403()
    {
        var admin = BuildAdmin("admin@student.ro");
        var student = BuildStudent(twoFactorEnabled: false);
        student.Suspend(admin.Id, "spam", until: null, CreatedAt);
        await SeedAsync(admin, student);
        var verifier = new FakeGoogleIdTokenVerifier();
        verifier.ReturnPayload("google-token-suspended", GoogleSubject, Email, Name);
        using var client = WithFakes(verifier).CreateClient();

        var response = await client.PostAsJsonAsync(Url, new GoogleSignInRequest("google-token-suspended"), Json);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var error = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        error!.Code.Should().Be(Member.AccountSuspendedCode);
        error.Status.Should().Be((int)HttpStatusCode.Forbidden);

        var tokenCount = await QueryDbAsync(db => db.Set<RefreshToken>().CountAsync());
        tokenCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_InvalidGoogleToken_When_SigningIn_Then_Returns401()
    {
        var verifier = new FakeGoogleIdTokenVerifier();
        verifier.ReturnFailure(Error.Validation("Auth.InvalidGoogleToken", "The Google sign-in token is not valid."));
        using var client = WithFakes(verifier).CreateClient();

        var response = await client.PostAsJsonAsync(Url, new GoogleSignInRequest("bad-token"), Json);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var error = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        error!.Code.Should().Be("Auth.InvalidGoogleToken");
        error.Status.Should().Be((int)HttpStatusCode.Unauthorized);

        var members = await QueryDbAsync(db => db.Set<Member>().CountAsync());
        members.Should().Be(0);
    }

    [Fact]
    public async Task Given_EmptyIdToken_When_SigningIn_Then_Returns401()
    {
        var verifier = new FakeGoogleIdTokenVerifier();
        verifier.ReturnFailure(Error.Validation("Auth.InvalidGoogleToken", "The Google sign-in token is not valid."));
        using var client = WithFakes(verifier).CreateClient();

        var response = await client.PostAsJsonAsync(Url, new GoogleSignInRequest(""), Json);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var error = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        error!.Code.Should().Be("Auth.InvalidGoogleToken");

        var members = await QueryDbAsync(db => db.Set<Member>().CountAsync());
        members.Should().Be(0);
    }

    [Fact]
    public async Task Given_FiveLoginAttemptsFromSameIp_When_SigningInAgain_Then_Returns429()
    {
        var verifier = new FakeGoogleIdTokenVerifier();
        verifier.ReturnFailure(Error.Validation("Auth.InvalidGoogleToken", "The Google sign-in token is not valid."));
        await using var app = WithFakesAndRemoteIp(verifier);
        var client = app.CreateClient();
        for (var i = 0; i < 5; i++)
            await client.SendAsync(GoogleRequestFromIp("10.0.0.5", new GoogleSignInRequest("x")));

        var response = await client.SendAsync(GoogleRequestFromIp("10.0.0.5", new GoogleSignInRequest("x")));

        response.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem!.Status.Should().Be((int)HttpStatusCode.TooManyRequests);
        problem.Code.Should().Be("Request.TooManyRequests");
        problem.Instance.Should().Be(Url);

        var members = await QueryDbAsync(db => db.Set<Member>().CountAsync());
        members.Should().Be(0);
    }

    private static HttpRequestMessage GoogleRequestFromIp(string ip, GoogleSignInRequest body)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, Url)
        {
            Content = JsonContent.Create(body, options: Json)
        };
        request.Headers.Add(TestRemoteIpStartupFilter.HeaderName, ip);
        return request;
    }

    private sealed class FakeGoogleIdTokenVerifier : IGoogleIdTokenVerifier
    {
        private readonly Dictionary<string, Result<GoogleTokenPayload>> _byToken = new(StringComparer.Ordinal);
        private Result<GoogleTokenPayload> _default =
            Result<GoogleTokenPayload>.Failure(Error.Validation("Auth.InvalidGoogleToken", "The Google sign-in token is not valid."));

        public void ReturnPayload(string idToken, string subject, string email, string name) =>
            _byToken[idToken] = new GoogleTokenPayload(subject, email, name);

        public void ReturnFailure(Error error) =>
            _default = Result<GoogleTokenPayload>.Failure(error);

        public Task<Result<GoogleTokenPayload>> VerifyAsync(string idToken, CancellationToken ct) =>
            Task.FromResult(_byToken.TryGetValue(idToken, out var result) ? result : _default);
    }
}
