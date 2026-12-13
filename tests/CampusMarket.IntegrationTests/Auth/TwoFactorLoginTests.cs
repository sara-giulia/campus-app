using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using CampusMarket.Api.Common.Email;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Features.Auth.Login;
using CampusMarket.Api.Features.Auth.TwoFactor;
using CampusMarket.Api.Infrastructure.Auth;
using CampusMarket.Api.Infrastructure.Persistence;
using CampusMarket.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace CampusMarket.IntegrationTests.Auth;

public sealed partial class TwoFactorLoginTests : IntegrationTestBase
{
    private const string Email = "ana@student.ro";
    private const string Password = "secret12";
    private const string LoginUrl = "/api/v1/auth/login";
    private const string VerifyUrl = "/api/v1/auth/login/verify-code";
    private static readonly DateTimeOffset CreatedAt = new(2026, 10, 1, 9, 0, 0, TimeSpan.Zero);
    private static readonly AspNetPasswordHasher Hasher = new();
    private static readonly Regex SixDigitCode = SixDigitCodeRegex();

    [GeneratedRegex(@"\b(\d{6})\b")]
    private static partial Regex SixDigitCodeRegex();

    private static Member BuildStudent(bool twoFactorEnabled)
    {
        var member = Member.Register("Ana Popescu", Email, Hasher.Hash(Password), CreatedAt).Value;
        if (twoFactorEnabled) member.SetTwoFactorEnabled(true);
        return member;
    }

    private static Member BuildAdmin() =>
        Member.Register("Admin", Email, Hasher.Hash(Password), CreatedAt, MemberRole.Admin).Value;

    private WebApplicationFactory<Program> WithEmailSender(CapturingEmailSender capturing) =>
        Factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IEmailSender>();
            services.AddSingleton<IEmailSender>(capturing);
        }));

    private WebApplicationFactory<Program> WithEmailSenderAndClock(CapturingEmailSender capturing, AdjustableTimeProvider clock) =>
        Factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IEmailSender>();
            services.AddSingleton<IEmailSender>(capturing);
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(clock);
        }));

    private WebApplicationFactory<Program> WithRemoteIpAndEmailSender(CapturingEmailSender capturing) =>
        Factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IEmailSender>();
            services.AddSingleton<IEmailSender>(capturing);
            services.AddSingleton<IStartupFilter, TestRemoteIpStartupFilter>();
        }));

    private static string ExtractCode(string body)
    {
        var match = SixDigitCode.Match(body);
        match.Success.Should().BeTrue("the email body should contain a 6-digit code");
        return match.Groups[1].Value;
    }

    private static HttpRequestMessage PostWithIp(string url, object body, string? ip)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = JsonContent.Create(body, options: Json)
        };
        if (ip is not null)
            request.Headers.Add(TestRemoteIpStartupFilter.HeaderName, ip);
        return request;
    }

    [Fact]
    public async Task Given_StudentWithTwoFactorOn_When_LoggingIn_Then_ReturnsChallengeAndSendsEmail()
    {
        // Arrange
        var member = BuildStudent(twoFactorEnabled: true);
        await SeedAsync(member);
        var emails = new CapturingEmailSender();
        await using var host = WithEmailSender(emails);
        var client = host.CreateClient();

        // Act
        var response = await client.PostAsJsonAsync(LoginUrl, new LoginRequest(Email, Password), Json);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<LoginResponse>(Json);
        body!.RequiresTwoFactor.Should().BeTrue();
        body.ChallengeId.Should().NotBeNull().And.NotBe(Guid.Empty);
        body.Token.Should().BeNull();
        body.ExpiresAt.Should().BeNull();
        response.FindRefreshCookie().Should().BeNull();

        emails.Items.Should().ContainSingle();
        emails.Items[0].To.Should().Be(Email);
        emails.Items[0].Subject.Should().Be("Your CampusMarket sign-in code");

        var challenge = await QueryDbAsync(db => db.Set<TwoFactorChallenge>().AsNoTracking().SingleAsync());
        challenge.MemberId.Should().Be(member.Id);
        challenge.Id.Should().Be(body.ChallengeId!.Value);
        challenge.ConsumedAt.Should().BeNull();
        challenge.Attempts.Should().Be(0);
        challenge.CodeHash.Should().HaveLength(64);

        var tokens = await QueryDbAsync(db => db.Set<RefreshToken>().CountAsync());
        tokens.Should().Be(0);
    }

    [Fact]
    public async Task Given_Admin_When_LoggingIn_Then_ReturnsChallengeEvenWithFlagOff()
    {
        // Arrange
        var admin = BuildAdmin();
        admin.IsTwoFactorEnabled.Should().BeFalse();
        await SeedAsync(admin);
        var emails = new CapturingEmailSender();
        await using var host = WithEmailSender(emails);
        var client = host.CreateClient();

        // Act
        var response = await client.PostAsJsonAsync(LoginUrl, new LoginRequest(Email, Password), Json);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<LoginResponse>(Json);
        body!.RequiresTwoFactor.Should().BeTrue();
        body.ChallengeId.Should().NotBeNull();
        body.Token.Should().BeNull();

        emails.Items.Should().ContainSingle();
        var code = ExtractCode(emails.Items[0].Body);

        // Verify the code works and gives real tokens.
        var verifyResponse = await client.PostAsJsonAsync(
            VerifyUrl, new VerifyTwoFactorCodeRequest(body.ChallengeId!.Value, code), Json);
        verifyResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var verifyBody = await verifyResponse.Content.ReadFromJsonAsync<LoginResponse>(Json);
        verifyBody!.Token.Should().NotBeNullOrWhiteSpace();
        verifyResponse.ShouldSetRefreshCookie();
    }

    [Fact]
    public async Task Given_StudentWithTwoFactorOff_When_LoggingIn_Then_ReturnsTokensWithoutChallenge()
    {
        // Arrange
        var member = BuildStudent(twoFactorEnabled: false);
        await SeedAsync(member);
        var emails = new CapturingEmailSender();
        await using var host = WithEmailSender(emails);
        var client = host.CreateClient();

        // Act
        var response = await client.PostAsJsonAsync(LoginUrl, new LoginRequest(Email, Password), Json);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<LoginResponse>(Json);
        body!.RequiresTwoFactor.Should().BeFalse();
        body.ChallengeId.Should().BeNull();
        body.Token.Should().NotBeNullOrWhiteSpace();
        response.ShouldSetRefreshCookie();

        emails.Items.Should().BeEmpty();
        var count = await QueryDbAsync(db => db.Set<TwoFactorChallenge>().CountAsync());
        count.Should().Be(0);
    }

    [Fact]
    public async Task Given_RightCode_When_VerifyingCode_Then_Returns200WithTokensAndConsumesChallenge()
    {
        // Arrange
        var member = BuildStudent(twoFactorEnabled: true);
        await SeedAsync(member);
        var emails = new CapturingEmailSender();
        await using var host = WithEmailSender(emails);
        var client = host.CreateClient();
        var loginResponse = await client.PostAsJsonAsync(LoginUrl, new LoginRequest(Email, Password), Json);
        var loginBody = (await loginResponse.Content.ReadFromJsonAsync<LoginResponse>(Json))!;
        var code = ExtractCode(emails.Items[^1].Body);

        // Act
        var response = await client.PostAsJsonAsync(
            VerifyUrl, new VerifyTwoFactorCodeRequest(loginBody.ChallengeId!.Value, code), Json);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<LoginResponse>(Json);
        body!.Token.Should().NotBeNullOrWhiteSpace();
        var refreshToken = response.ShouldSetRefreshCookie();
        await response.ShouldNotExposeAsync(refreshToken);
        body.ExpiresAt.Should().NotBeNull();
        body.RequiresTwoFactor.Should().BeFalse();

        var challenge = await QueryDbAsync(db => db.Set<TwoFactorChallenge>().AsNoTracking().SingleAsync());
        challenge.ConsumedAt.Should().NotBeNull();

        var tokens = await QueryDbAsync(db => db.Set<RefreshToken>().AsNoTracking()
            .Where(t => t.MemberId == member.Id).ToListAsync());
        tokens.Should().ContainSingle();
        tokens[0].TokenHash.Should().Be(RefreshToken.Hash(refreshToken));
    }

    [Fact]
    public async Task Given_WrongCode_When_VerifyingCode_Then_Returns400AndIncrementsAttempts()
    {
        // Arrange
        var member = BuildStudent(twoFactorEnabled: true);
        await SeedAsync(member);
        var emails = new CapturingEmailSender();
        await using var host = WithEmailSender(emails);
        var client = host.CreateClient();
        var loginResponse = await client.PostAsJsonAsync(LoginUrl, new LoginRequest(Email, Password), Json);
        var loginBody = (await loginResponse.Content.ReadFromJsonAsync<LoginResponse>(Json))!;
        var wrongCode = GetWrongCode(ExtractCode(emails.Items[^1].Body));

        // Act
        var response = await client.PostAsJsonAsync(
            VerifyUrl, new VerifyTwoFactorCodeRequest(loginBody.ChallengeId!.Value, wrongCode), Json);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var error = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        error!.Code.Should().Be("Auth.InvalidTwoFactorCode");
        error.Status.Should().Be((int)HttpStatusCode.BadRequest);

        var challenge = await QueryDbAsync(db => db.Set<TwoFactorChallenge>().AsNoTracking().SingleAsync());
        challenge.Attempts.Should().Be(1);
        challenge.ConsumedAt.Should().BeNull();

        var tokens = await QueryDbAsync(db => db.Set<RefreshToken>().CountAsync());
        tokens.Should().Be(0);
    }

    [Fact]
    public async Task Given_FiveWrongCodes_When_SixthCallWithRightCode_Then_Returns400Expired()
    {
        // Arrange
        // Uses distinct IP partitions so the login rate limit (5/min) does not block the six wrong attempts.
        var member = BuildStudent(twoFactorEnabled: true);
        await SeedAsync(member);
        var emails = new CapturingEmailSender();
        await using var host = WithRemoteIpAndEmailSender(emails);
        var client = host.CreateClient();

        var loginRequest = PostWithIp(LoginUrl, new LoginRequest(Email, Password), "10.0.0.1");
        var loginResponse = await client.SendAsync(loginRequest);
        loginResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var loginBody = (await loginResponse.Content.ReadFromJsonAsync<LoginResponse>(Json))!;
        var plain = ExtractCode(emails.Items[^1].Body);
        var wrong = GetWrongCode(plain);

        // Five wrong attempts on ip 10.0.0.2 (clean partition).
        for (var i = 0; i < 5; i++)
        {
            var attempt = PostWithIp(VerifyUrl,
                new VerifyTwoFactorCodeRequest(loginBody.ChallengeId!.Value, wrong), "10.0.0.2");
            var attemptResponse = await client.SendAsync(attempt);
            attemptResponse.StatusCode.Should().Be(HttpStatusCode.BadRequest);
            var attemptError = await attemptResponse.Content.ReadFromJsonAsync<ProblemResponse>(Json);
            attemptError!.Code.Should().Be("Auth.InvalidTwoFactorCode");
        }

        // Act: sixth call (even with the right code) on a fresh IP so the rate limiter does not interfere.
        var finalRequest = PostWithIp(VerifyUrl,
            new VerifyTwoFactorCodeRequest(loginBody.ChallengeId!.Value, plain), "10.0.0.3");
        var response = await client.SendAsync(finalRequest);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var error = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        error!.Code.Should().Be("Auth.TwoFactorChallengeExpired");
        error.Status.Should().Be((int)HttpStatusCode.BadRequest);

        var challenge = await QueryDbAsync(db => db.Set<TwoFactorChallenge>().AsNoTracking().SingleAsync());
        challenge.Attempts.Should().Be(5);
        challenge.ConsumedAt.Should().BeNull();

        var tokens = await QueryDbAsync(db => db.Set<RefreshToken>().CountAsync());
        tokens.Should().Be(0);
    }

    [Fact]
    public async Task Given_ExpiredChallenge_When_VerifyingCode_Then_Returns400Expired()
    {
        // Arrange
        var member = BuildStudent(twoFactorEnabled: true);
        await SeedAsync(member);
        var emails = new CapturingEmailSender();
        var clock = new AdjustableTimeProvider();
        await using var host = WithEmailSenderAndClock(emails, clock);
        var client = host.CreateClient();
        var loginResponse = await client.PostAsJsonAsync(LoginUrl, new LoginRequest(Email, Password), Json);
        var loginBody = (await loginResponse.Content.ReadFromJsonAsync<LoginResponse>(Json))!;
        var code = ExtractCode(emails.Items[^1].Body);

        clock.Advance(TimeSpan.FromMinutes(11));

        // Act
        var response = await client.PostAsJsonAsync(
            VerifyUrl, new VerifyTwoFactorCodeRequest(loginBody.ChallengeId!.Value, code), Json);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var error = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        error!.Code.Should().Be("Auth.TwoFactorChallengeExpired");
        error.Status.Should().Be((int)HttpStatusCode.BadRequest);

        var tokens = await QueryDbAsync(db => db.Set<RefreshToken>().CountAsync());
        tokens.Should().Be(0);
    }

    [Fact]
    public async Task Given_ConsumedChallenge_When_VerifyingCodeAgain_Then_Returns400Expired()
    {
        // Arrange
        var member = BuildStudent(twoFactorEnabled: true);
        await SeedAsync(member);
        var emails = new CapturingEmailSender();
        await using var host = WithEmailSender(emails);
        var client = host.CreateClient();
        var loginResponse = await client.PostAsJsonAsync(LoginUrl, new LoginRequest(Email, Password), Json);
        var loginBody = (await loginResponse.Content.ReadFromJsonAsync<LoginResponse>(Json))!;
        var code = ExtractCode(emails.Items[^1].Body);
        var firstVerify = await client.PostAsJsonAsync(
            VerifyUrl, new VerifyTwoFactorCodeRequest(loginBody.ChallengeId!.Value, code), Json);
        firstVerify.StatusCode.Should().Be(HttpStatusCode.OK);

        // Act
        var response = await client.PostAsJsonAsync(
            VerifyUrl, new VerifyTwoFactorCodeRequest(loginBody.ChallengeId!.Value, code), Json);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var error = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        error!.Code.Should().Be("Auth.TwoFactorChallengeExpired");
        error.Status.Should().Be((int)HttpStatusCode.BadRequest);

        var tokens = await QueryDbAsync(db => db.Set<RefreshToken>().CountAsync());
        tokens.Should().Be(1);
    }

    [Fact]
    public async Task Given_UnknownChallengeId_When_VerifyingCode_Then_Returns400Expired()
    {
        // Arrange
        var emails = new CapturingEmailSender();
        await using var host = WithEmailSender(emails);
        var client = host.CreateClient();

        // Act
        var response = await client.PostAsJsonAsync(
            VerifyUrl, new VerifyTwoFactorCodeRequest(Guid.NewGuid(), "123456"), Json);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var error = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        error!.Code.Should().Be("Auth.TwoFactorChallengeExpired");
        error.Status.Should().Be((int)HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Given_SixLoginsInQuickSuccession_When_LoggingInAgain_Then_Returns429()
    {
        // Arrange
        var member = BuildStudent(twoFactorEnabled: true);
        await SeedAsync(member);
        var emails = new CapturingEmailSender();
        await using var host = WithEmailSender(emails);
        var client = host.CreateClient();
        for (var i = 0; i < 5; i++)
            await client.PostAsJsonAsync(LoginUrl, new LoginRequest(Email, Password), Json);

        // Act
        var response = await client.PostAsJsonAsync(LoginUrl, new LoginRequest(Email, Password), Json);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem!.Code.Should().Be("Request.TooManyRequests");
    }

    [Fact]
    public async Task Given_SixVerifyCodeCallsInQuickSuccession_When_VerifyingAgain_Then_Returns429()
    {
        // Arrange
        // Login from ip1 so the verify-code partition (ip2) keeps all 5 slots free for the 5 successful calls.
        var member = BuildStudent(twoFactorEnabled: true);
        await SeedAsync(member);
        var emails = new CapturingEmailSender();
        await using var host = WithRemoteIpAndEmailSender(emails);
        var client = host.CreateClient();
        var loginRequest = PostWithIp(LoginUrl, new LoginRequest(Email, Password), "10.0.0.1");
        var loginResponse = await client.SendAsync(loginRequest);
        var loginBody = (await loginResponse.Content.ReadFromJsonAsync<LoginResponse>(Json))!;
        var wrong = GetWrongCode(ExtractCode(emails.Items[^1].Body));

        for (var i = 0; i < 5; i++)
        {
            var attempt = PostWithIp(VerifyUrl,
                new VerifyTwoFactorCodeRequest(loginBody.ChallengeId!.Value, wrong), "10.0.0.2");
            await client.SendAsync(attempt);
        }

        // Act
        var finalRequest = PostWithIp(VerifyUrl,
            new VerifyTwoFactorCodeRequest(loginBody.ChallengeId!.Value, wrong), "10.0.0.2");
        var response = await client.SendAsync(finalRequest);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem!.Code.Should().Be("Request.TooManyRequests");
    }

    [Fact]
    public async Task Given_MemberSuspendedBetweenLoginAndVerify_When_VerifyingCode_Then_Returns403AccountSuspended()
    {
        // Arrange
        var member = BuildStudent(twoFactorEnabled: true);
        await SeedAsync(member);
        var emails = new CapturingEmailSender();
        await using var host = WithEmailSender(emails);
        var client = host.CreateClient();
        var loginResponse = await client.PostAsJsonAsync(LoginUrl, new LoginRequest(Email, Password), Json);
        var loginBody = (await loginResponse.Content.ReadFromJsonAsync<LoginResponse>(Json))!;
        var code = ExtractCode(emails.Items[^1].Body);
        await SuspendInTheDatabaseAsync(member.Id);

        // Act
        var response = await client.PostAsJsonAsync(
            VerifyUrl, new VerifyTwoFactorCodeRequest(loginBody.ChallengeId!.Value, code), Json);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        var error = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        error!.Code.Should().Be("Auth.AccountSuspended");
        error.Status.Should().Be((int)HttpStatusCode.Forbidden);

        var tokens = await QueryDbAsync(db => db.Set<RefreshToken>().CountAsync());
        tokens.Should().Be(0);
    }

    private async Task SuspendInTheDatabaseAsync(Guid memberId)
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CampusMarketDbContext>();
        var member = await db.Set<Member>().SingleAsync(m => m.Id == memberId);
        member.Suspend(Guid.Parse("33333333-3333-3333-3333-333333333333"), "fraud", null, DateTimeOffset.UtcNow.AddMinutes(-1));
        await db.SaveChangesAsync();
    }

    private static string GetWrongCode(string realCode) =>
        realCode == "000000" ? "111111" : "000000";

    // Captures every email so the test can read the 6-digit code.
    internal sealed class CapturingEmailSender : IEmailSender
    {
        private readonly ConcurrentQueue<SentEmail> _items = new();

        public List<SentEmail> Items => _items.ToList();

        public Task SendAsync(string to, string subject, string body, CancellationToken ct = default)
        {
            _items.Enqueue(new SentEmail(to, subject, body));
            return Task.CompletedTask;
        }
    }

    internal sealed record SentEmail(string To, string Subject, string Body);
}
