using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using CampusMarket.Api.Common.Auth;
using CampusMarket.Api.Common.Email;
using CampusMarket.Api.Domain.AuditLog;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Features.Auth.Login;
using CampusMarket.Api.Features.Auth.ResetPassword;
using CampusMarket.Api.Infrastructure.Auth;
using CampusMarket.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace CampusMarket.IntegrationTests.Auth;

// Per-account login lockout (Auth:Lockout): MaxFailedAttempts wrong passwords within FailureWindow lock the account
// for LockoutDuration. Every test runs on a copy of the API with an AdjustableTimeProvider (the window and the end
// of the lock without waiting), a RecordingEmailSender, and a raised per-IP "login" limit unless the test is about it.
public sealed class LoginLockoutTests : IntegrationTestBase
{
    private const string Url = "/api/v1/auth/login";
    private const string Email = "ana@student.ro";
    private const string Password = "secret12";
    private const string WrongPassword = "wrong-password";
    private const string NewPassword = "new-secret12";
    private const string RaisedLoginLimit = "1000";

    private static readonly DateTimeOffset CreatedAt = new(2026, 10, 1, 9, 0, 0, TimeSpan.Zero);

    private readonly AdjustableTimeProvider _clock = new();
    private readonly RecordingEmailSender _emails = new();

    [Fact]
    public async Task Given_FourWrongPasswords_When_TheFifthIsWrong_Then_Returns401AndLocksTheAccount()
    {
        // Arrange
        var member = Student();
        await SeedAsync(member);
        await using var api = LockoutApi();
        using var client = api.CreateClient();
        await FailLoginsAsync(client, Email, 4);
        var lockout = LockoutSettings(api);
        var before = _clock.GetUtcNow().ToMicroseconds();

        // Act
        var response = await LoginAsync(client, Email, WrongPassword);

        // Assert
        await AssertInvalidCredentialsAsync(response);

        var saved = await SavedMemberAsync(member.Id);
        saved.LockedUntil.Should().NotBeNull();
        saved.LockedUntil!.Value.Should().BeOnOrAfter(before + lockout.LockoutDuration)
            .And.BeOnOrBefore(_clock.GetUtcNow() + lockout.LockoutDuration);
        saved.FailedLoginCount.Should().Be(0);
        saved.FirstFailedLoginAt.Should().BeNull();
    }

    [Fact]
    public async Task Given_ThreeWrongPasswords_When_TheFourthIsWrong_Then_TheAccountIsNotLockedYet()
    {
        // Arrange
        var member = Student();
        await SeedAsync(member);
        await using var api = LockoutApi();
        using var client = api.CreateClient();
        await FailLoginsAsync(client, Email, 3);

        // Act
        var response = await LoginAsync(client, Email, WrongPassword);

        // Assert
        await AssertInvalidCredentialsAsync(response);

        var saved = await SavedMemberAsync(member.Id);
        saved.FailedLoginCount.Should().Be(4);
        saved.FirstFailedLoginAt.Should().NotBeNull();
        saved.LockedUntil.Should().BeNull();
        (await AuditEntriesAsync()).Should().BeEmpty();
    }

    [Fact]
    public async Task Given_LockedAccount_When_LoggingInWithTheRightPassword_Then_Returns401WithTheSameBodyAsAWrongPassword()
    {
        // Arrange
        var member = Student();
        await SeedAsync(member);
        await using var api = LockoutApi();
        using var client = api.CreateClient();
        var wrongPasswordBody = await FailLoginsAsync(client, Email, 5);
        var lockedUntil = (await SavedMemberAsync(member.Id)).LockedUntil;

        // Act
        var response = await LoginAsync(client, Email, Password);

        // Assert
        await AssertInvalidCredentialsAsync(response);
        WithoutTraceId(await response.Content.ReadAsStringAsync()).Should().Be(WithoutTraceId(wrongPasswordBody));

        var saved = await SavedMemberAsync(member.Id);
        saved.LockedUntil.Should().Be(lockedUntil);
        saved.FailedLoginCount.Should().Be(0);
        (await QueryDbAsync(db => db.Set<RefreshToken>().CountAsync())).Should().Be(0);
    }

    [Fact]
    public async Task Given_LockedAccount_When_TheLockoutDurationHasPassed_Then_TheRightPasswordReturns200AndClearsTheLock()
    {
        // Arrange
        var member = Student();
        await SeedAsync(member);
        await using var api = LockoutApi();
        using var client = api.CreateClient();
        await FailLoginsAsync(client, Email, 5);
        _clock.Advance(LockoutSettings(api).LockoutDuration);

        // Act
        var response = await LoginAsync(client, Email, Password);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<LoginResponse>(Json);
        body!.Token.Should().NotBeNullOrWhiteSpace();
        body.RefreshToken.Should().NotBeNullOrWhiteSpace();

        var saved = await SavedMemberAsync(member.Id);
        saved.LockedUntil.Should().BeNull();
        saved.FailedLoginCount.Should().Be(0);
        saved.FirstFailedLoginAt.Should().BeNull();
        (await QueryDbAsync(db => db.Set<RefreshToken>().CountAsync(t => t.MemberId == member.Id))).Should().Be(1);
    }

    [Fact]
    public async Task Given_FourWrongPasswords_When_AnotherFailureComesAfterTheWindow_Then_ANewCountStartsAndTheAccountIsNotLocked()
    {
        // Arrange
        var member = Student();
        await SeedAsync(member);
        await using var api = LockoutApi();
        using var client = api.CreateClient();
        await FailLoginsAsync(client, Email, 4);
        _clock.Advance(LockoutSettings(api).FailureWindow);
        var before = _clock.GetUtcNow().ToMicroseconds();

        // Act
        var response = await LoginAsync(client, Email, WrongPassword);

        // Assert
        await AssertInvalidCredentialsAsync(response);

        var saved = await SavedMemberAsync(member.Id);
        saved.FailedLoginCount.Should().Be(1);
        saved.FirstFailedLoginAt!.Value.Should().BeOnOrAfter(before).And.BeOnOrBefore(_clock.GetUtcNow());
        saved.LockedUntil.Should().BeNull();
        (await AuditEntriesAsync()).Should().BeEmpty();
    }

    [Fact]
    public async Task Given_FiveFailuresOnAnUnknownEmail_When_LoggingInAgain_Then_Returns401AndNothingIsTracked()
    {
        // Arrange
        var member = Student();
        await SeedAsync(member);
        await using var api = LockoutApi();
        using var client = api.CreateClient();
        var wrongPasswordBody = await FailLoginsAsync(client, "ghost@student.ro", 5);

        // Act
        var response = await LoginAsync(client, "ghost@student.ro", Password);

        // Assert
        await AssertInvalidCredentialsAsync(response);
        WithoutTraceId(await response.Content.ReadAsStringAsync()).Should().Be(WithoutTraceId(wrongPasswordBody));

        (await QueryDbAsync(db => db.Set<Member>().CountAsync())).Should().Be(1);
        var saved = await SavedMemberAsync(member.Id);
        saved.FailedLoginCount.Should().Be(0);
        saved.FirstFailedLoginAt.Should().BeNull();
        saved.LockedUntil.Should().BeNull();
        (await AuditEntriesAsync()).Should().BeEmpty();
    }

    [Fact]
    public async Task Given_LockedAdmin_When_LoggingInWithTheRightPassword_Then_Returns401WithoutChallengeOrEmail()
    {
        // Arrange
        var admin = Member.Register("Admin", Email, new AspNetPasswordHasher().Hash(Password), CreatedAt, MemberRole.Admin).Value;
        await SeedAsync(admin);
        await using var api = LockoutApi();
        using var client = api.CreateClient();
        await FailLoginsAsync(client, Email, 5);

        // Act
        var response = await LoginAsync(client, Email, Password);

        // Assert
        await AssertInvalidCredentialsAsync(response);

        _emails.Sent.Should().BeEmpty();
        (await QueryDbAsync(db => db.Set<TwoFactorChallenge>().CountAsync())).Should().Be(0);
        (await QueryDbAsync(db => db.Set<RefreshToken>().CountAsync())).Should().Be(0);
        (await SavedMemberAsync(admin.Id)).LockedUntil.Should().NotBeNull();
    }

    [Fact]
    public async Task Given_LockedAccount_When_ResettingThePassword_Then_Returns204AndClearsTheLock()
    {
        // Arrange
        var member = Student();
        var (token, plainToken) = PasswordResetToken.Create(member.Id, DateTimeOffset.UtcNow);
        await SeedAsync(member, token);
        await using var api = LockoutApi();
        using var client = api.CreateClient();
        await FailLoginsAsync(client, Email, 5);
        (await SavedMemberAsync(member.Id)).LockedUntil.Should().NotBeNull();

        // Act
        var response = await client.PostAsJsonAsync(
            "/api/v1/auth/reset-password", new ResetPasswordRequest(plainToken, NewPassword, NewPassword), Json);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await response.Content.ReadAsStringAsync()).Should().BeEmpty();

        var saved = await SavedMemberAsync(member.Id);
        saved.LockedUntil.Should().BeNull();
        saved.FailedLoginCount.Should().Be(0);
        saved.FirstFailedLoginAt.Should().BeNull();
        new AspNetPasswordHasher().Verify(saved.PasswordHash!, NewPassword).Should().BeTrue();
    }

    [Fact]
    public async Task Given_LockedAccountWhosePasswordWasReset_When_LoggingInWithTheNewPassword_Then_Returns200()
    {
        // Arrange
        var member = Student();
        var (token, plainToken) = PasswordResetToken.Create(member.Id, DateTimeOffset.UtcNow);
        await SeedAsync(member, token);
        await using var api = LockoutApi();
        using var client = api.CreateClient();
        await FailLoginsAsync(client, Email, 5);
        var reset = await client.PostAsJsonAsync(
            "/api/v1/auth/reset-password", new ResetPasswordRequest(plainToken, NewPassword, NewPassword), Json);
        reset.StatusCode.Should().Be(HttpStatusCode.NoContent);

        // Act
        var response = await LoginAsync(client, Email, NewPassword);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<LoginResponse>(Json);
        body!.Token.Should().NotBeNullOrWhiteSpace();

        var saved = await SavedMemberAsync(member.Id);
        saved.LockedUntil.Should().BeNull();
        saved.FailedLoginCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_LockedAccount_When_MoreLoginsFail_Then_TheAccountLockedAuditEntryIsWrittenOnceForTheMember()
    {
        // Arrange
        var member = Student();
        await SeedAsync(member);
        await using var api = LockoutApi();
        using var client = api.CreateClient();
        var before = _clock.GetUtcNow().ToMicroseconds();
        await FailLoginsAsync(client, Email, 6);

        // Act
        var response = await LoginAsync(client, Email, WrongPassword);

        // Assert
        await AssertInvalidCredentialsAsync(response);

        var saved = await SavedMemberAsync(member.Id);
        var entries = await AuditEntriesAsync();
        var entry = entries.Should().ContainSingle().Subject;
        entry.Action.Should().Be(AuditAction.AccountLocked);
        entry.ActorId.Should().BeNull();
        entry.ActorRole.Should().Be(AuditActorRole.System);
        entry.TargetType.Should().Be(AuditTargetType.Member);
        entry.TargetId.Should().Be(member.Id.ToString());
        entry.OccurredAt.Should().BeOnOrAfter(before).And.BeOnOrBefore(_clock.GetUtcNow());
        saved.LockedUntil.Should().Be(entry.OccurredAt + LockoutSettings(api).LockoutDuration);

        entry.Details.Should().StartWith("lockedUntil=");
        var detailsLockedUntil = DateTimeOffset.Parse(entry.Details!["lockedUntil=".Length..], CultureInfo.InvariantCulture);
        detailsLockedUntil.ToMicroseconds().Should().Be(saved.LockedUntil!.Value);
        saved.FailedLoginCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_AccountLockedFromOneIp_When_LoggingInWithTheRightPasswordFromAnotherIp_Then_Returns401()
    {
        // Arrange: the real per-IP limit (5); the five failures from 10.0.0.1 use it up and lock the account.
        var member = Student();
        await SeedAsync(member);
        await using var api = LockoutApi(loginPermitLimit: null);
        using var client = api.CreateClient();
        await FailLoginsAsync(client, Email, 5, "10.0.0.1");

        // Act
        var response = await LoginAsync(client, Email, Password, "10.0.0.2");

        // Assert: another IP has its own limit (no 429), but the lock follows the account.
        await AssertInvalidCredentialsAsync(response);
        (await SavedMemberAsync(member.Id)).LockedUntil.Should().NotBeNull();
        (await QueryDbAsync(db => db.Set<RefreshToken>().CountAsync())).Should().Be(0);
    }

    [Fact]
    public async Task Given_PerIpLimitRaisedToSix_When_TheSixthLoginComesAfterTheLock_Then_Returns401NotTooManyRequests()
    {
        // Arrange
        var member = Student();
        await SeedAsync(member);
        await using var api = LockoutApi(loginPermitLimit: "6");
        using var client = api.CreateClient();
        await FailLoginsAsync(client, Email, 5, "10.0.0.1");

        // Act
        var response = await LoginAsync(client, Email, Password, "10.0.0.1");

        // Assert
        await AssertInvalidCredentialsAsync(response);
        (await SavedMemberAsync(member.Id)).LockedUntil.Should().NotBeNull();
        (await AuditEntriesAsync()).Should().ContainSingle();
    }

    [Fact]
    public async Task Given_PerIpLimitRaisedToSix_When_TheSeventhLoginComesFromTheSameIp_Then_Returns429AndTheLockIsUnchanged()
    {
        // Arrange
        var member = Student();
        await SeedAsync(member);
        await using var api = LockoutApi(loginPermitLimit: "6");
        using var client = api.CreateClient();
        await FailLoginsAsync(client, Email, 6, "10.0.0.1");
        var lockedUntil = (await SavedMemberAsync(member.Id)).LockedUntil;

        // Act
        var response = await LoginAsync(client, Email, Password, "10.0.0.1");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem!.Status.Should().Be((int)HttpStatusCode.TooManyRequests);
        problem.Code.Should().Be("Request.TooManyRequests");
        problem.Instance.Should().Be(Url);
        problem.TraceId.Should().NotBeEmpty();

        var saved = await SavedMemberAsync(member.Id);
        saved.LockedUntil.Should().NotBeNull().And.Be(lockedUntil);
        (await AuditEntriesAsync()).Should().ContainSingle();
    }

    [Fact]
    public async Task Given_AnotherAccountLockedFromTheSameIp_When_LoggingInWithTheRightPassword_Then_Returns200()
    {
        // Arrange
        var member = Student();
        var other = Member.Register("Bogdan Ionescu", "bogdan@student.ro", new AspNetPasswordHasher().Hash(Password), CreatedAt).Value;
        await SeedAsync(member, other);
        await using var api = LockoutApi();
        using var client = api.CreateClient();
        await FailLoginsAsync(client, "bogdan@student.ro", 5);

        // Act
        var response = await LoginAsync(client, Email, Password);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<LoginResponse>(Json);
        body!.Token.Should().NotBeNullOrWhiteSpace();

        (await SavedMemberAsync(other.Id)).LockedUntil.Should().NotBeNull();
        (await SavedMemberAsync(member.Id)).LockedUntil.Should().BeNull();
        var entry = (await AuditEntriesAsync()).Should().ContainSingle().Subject;
        entry.TargetId.Should().Be(other.Id.ToString());
    }

    private static Member Student() =>
        Member.Register("Ana Popescu", Email, new AspNetPasswordHasher().Hash(Password), CreatedAt).Value;

    // A copy of the API with the adjustable clock, the recording email sender and the connection address taken
    // from X-Test-Remote-Ip. loginPermitLimit null keeps the real per-IP "login" limit (5 per minute).
    private WebApplicationFactory<Program> LockoutApi(string? loginPermitLimit = RaisedLoginLimit) =>
        Factory.WithWebHostBuilder(builder =>
        {
            if (loginPermitLimit is not null)
                builder.UseSetting("RateLimiting:LoginPermitLimit", loginPermitLimit);
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<TimeProvider>();
                services.AddSingleton<TimeProvider>(_clock);
                services.RemoveAll<IEmailSender>();
                services.AddSingleton<IEmailSender>(_emails);
                services.AddSingleton<IStartupFilter, TestRemoteIpStartupFilter>();
            });
        });

    private static LockoutOptions LockoutSettings(WebApplicationFactory<Program> api) =>
        api.Services.GetRequiredService<IOptions<LockoutOptions>>().Value;

    private static async Task<HttpResponseMessage> LoginAsync(HttpClient client, string email, string password, string ip = "10.0.0.9")
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, Url)
        {
            Content = JsonContent.Create(new LoginRequest(email, password), options: Json)
        };
        request.Headers.Add(TestRemoteIpStartupFilter.HeaderName, ip);
        return await client.SendAsync(request);
    }

    // Logs in with a wrong password the given number of times, checks each 401 and returns the last body.
    private static async Task<string> FailLoginsAsync(HttpClient client, string email, int times, string ip = "10.0.0.9")
    {
        var body = "";
        for (var attempt = 0; attempt < times; attempt++)
        {
            var response = await LoginAsync(client, email, WrongPassword, ip);
            response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
            body = await response.Content.ReadAsStringAsync();
        }

        return body;
    }

    // The ProblemDetails body without its traceId, which is different on every request: the rest must be identical.
    private static string WithoutTraceId(string body)
    {
        var json = JsonNode.Parse(body)!.AsObject();
        json.Remove("traceId").Should().BeTrue();
        return json.ToJsonString();
    }

    private static async Task AssertInvalidCredentialsAsync(HttpResponseMessage response)
    {
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var error = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        error!.Code.Should().Be("Auth.InvalidCredentials");
        error.Status.Should().Be((int)HttpStatusCode.Unauthorized);
    }

    private Task<Member> SavedMemberAsync(Guid id) =>
        QueryDbAsync(db => db.Set<Member>().AsNoTracking().SingleAsync(m => m.Id == id));

    private Task<List<AuditEntry>> AuditEntriesAsync() =>
        QueryDbAsync(db => db.Set<AuditEntry>().AsNoTracking().ToListAsync());
}
