using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using CampusMarket.Api.Common.Email;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Features.Auth.Login;
using CampusMarket.Api.Features.Auth.TwoFactor;
using CampusMarket.Api.Infrastructure.Auth;
using CampusMarket.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace CampusMarket.IntegrationTests.Auth;

public sealed partial class ResendTwoFactorCodeTests : IntegrationTestBase
{
    private const string Email = "ana@student.ro";
    private const string Password = "secret12";
    private const string LoginUrl = "/api/v1/auth/login";
    private const string VerifyUrl = "/api/v1/auth/login/verify-code";
    private const string ResendUrl = "/api/v1/auth/login/resend-code";
    private static readonly DateTimeOffset CreatedAt = new(2026, 10, 1, 9, 0, 0, TimeSpan.Zero);
    private static readonly AspNetPasswordHasher Hasher = new();
    private static readonly Regex SixDigitCode = SixDigitCodeRegex();

    [GeneratedRegex(@"\b(\d{6})\b")]
    private static partial Regex SixDigitCodeRegex();

    private static Member BuildStudent()
    {
        var member = Member.Register("Ana Popescu", Email, Hasher.Hash(Password), CreatedAt).Value;
        member.SetTwoFactorEnabled(true);
        return member;
    }

    private WebApplicationFactory<Program> WithEmailSenderAndClock(CapturingEmailSender capturing, AdjustableTimeProvider clock) =>
        Factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IEmailSender>();
            services.AddSingleton<IEmailSender>(capturing);
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(clock);
        }));

    private static string ExtractCode(string body)
    {
        var match = SixDigitCode.Match(body);
        match.Success.Should().BeTrue("the email body should contain a 6-digit code");
        return match.Groups[1].Value;
    }

    private static async Task<(Guid ChallengeId, string FirstCode)> StartLoginAsync(HttpClient client, CapturingEmailSender emails)
    {
        var response = await client.PostAsJsonAsync(LoginUrl, new LoginRequest(Email, Password), Json);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = (await response.Content.ReadFromJsonAsync<LoginResponse>(Json))!;
        return (body.ChallengeId!.Value, ExtractCode(emails.Items[^1].Body));
    }

    [Fact]
    public async Task Given_FreshChallenge_When_ResendingImmediately_Then_Returns400TooSoonAndNoNewEmail()
    {
        // Arrange
        await SeedAsync(BuildStudent());
        var emails = new CapturingEmailSender();
        var clock = new AdjustableTimeProvider();
        await using var host = WithEmailSenderAndClock(emails, clock);
        var client = host.CreateClient();
        var (challengeId, _) = await StartLoginAsync(client, emails);

        // Act
        var response = await client.PostAsJsonAsync(ResendUrl, new ResendTwoFactorCodeRequest(challengeId), Json);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var error = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        error!.Code.Should().Be("Auth.TwoFactorResendTooSoon");
        error.Status.Should().Be((int)HttpStatusCode.BadRequest);

        emails.Items.Should().ContainSingle();
    }

    [Fact]
    public async Task Given_Cooldown_When_ResendingAfter60Seconds_Then_Returns204AndNewCodeWorks()
    {
        // Arrange
        var member = BuildStudent();
        await SeedAsync(member);
        var emails = new CapturingEmailSender();
        var clock = new AdjustableTimeProvider();
        await using var host = WithEmailSenderAndClock(emails, clock);
        var client = host.CreateClient();
        var (challengeId, firstCode) = await StartLoginAsync(client, emails);
        clock.Advance(TimeSpan.FromSeconds(61));

        // Act
        var response = await client.PostAsJsonAsync(ResendUrl, new ResendTwoFactorCodeRequest(challengeId), Json);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await response.Content.ReadAsStringAsync()).Should().BeEmpty();

        emails.Items.Should().HaveCount(2);
        var newCode = ExtractCode(emails.Items[^1].Body);
        newCode.Should().NotBe(firstCode);

        var challenge = await QueryDbAsync(db => db.Set<TwoFactorChallenge>().AsNoTracking().SingleAsync());
        challenge.Attempts.Should().Be(0);
        challenge.CodeHash.Should().Be(TwoFactorChallenge.Hash(newCode));
        challenge.CodeHash.Should().NotBe(TwoFactorChallenge.Hash(firstCode));

        // The old code no longer works.
        var oldCodeResponse = await client.PostAsJsonAsync(
            VerifyUrl, new VerifyTwoFactorCodeRequest(challengeId, firstCode), Json);
        oldCodeResponse.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var oldError = await oldCodeResponse.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        oldError!.Code.Should().Be("Auth.InvalidTwoFactorCode");

        // The new code works.
        var newCodeResponse = await client.PostAsJsonAsync(
            VerifyUrl, new VerifyTwoFactorCodeRequest(challengeId, newCode), Json);
        newCodeResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var verified = await newCodeResponse.Content.ReadFromJsonAsync<LoginResponse>(Json);
        verified!.Token.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task Given_ConsumedChallenge_When_Resending_Then_Returns400Expired()
    {
        // Arrange
        await SeedAsync(BuildStudent());
        var emails = new CapturingEmailSender();
        var clock = new AdjustableTimeProvider();
        await using var host = WithEmailSenderAndClock(emails, clock);
        var client = host.CreateClient();
        var (challengeId, code) = await StartLoginAsync(client, emails);
        var verify = await client.PostAsJsonAsync(
            VerifyUrl, new VerifyTwoFactorCodeRequest(challengeId, code), Json);
        verify.StatusCode.Should().Be(HttpStatusCode.OK);

        // Act
        var response = await client.PostAsJsonAsync(ResendUrl, new ResendTwoFactorCodeRequest(challengeId), Json);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var error = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        error!.Code.Should().Be("Auth.TwoFactorChallengeExpired");
        error.Status.Should().Be((int)HttpStatusCode.BadRequest);

        emails.Items.Should().ContainSingle();
    }

    [Fact]
    public async Task Given_UnknownChallengeId_When_Resending_Then_Returns204AndNoEmail()
    {
        // Arrange
        var emails = new CapturingEmailSender();
        var clock = new AdjustableTimeProvider();
        await using var host = WithEmailSenderAndClock(emails, clock);
        var client = host.CreateClient();

        // Act
        var response = await client.PostAsJsonAsync(ResendUrl, new ResendTwoFactorCodeRequest(Guid.NewGuid()), Json);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await response.Content.ReadAsStringAsync()).Should().BeEmpty();
        emails.Items.Should().BeEmpty();

        var count = await QueryDbAsync(db => db.Set<TwoFactorChallenge>().CountAsync());
        count.Should().Be(0);
    }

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
