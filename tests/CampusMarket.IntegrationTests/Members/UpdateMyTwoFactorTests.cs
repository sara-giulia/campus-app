using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using CampusMarket.Api.Common.Email;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Features.Auth.Login;
using CampusMarket.Api.Features.Members.GetMyProfile;
using CampusMarket.Api.Features.Members.UpdateMyTwoFactor;
using CampusMarket.Api.Infrastructure.Auth;
using CampusMarket.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace CampusMarket.IntegrationTests.Members;

public sealed class UpdateMyTwoFactorTests : IntegrationTestBase
{
    private const string Email = "ana@student.ro";
    private const string Password = "secret12";
    private const string UpdateUrl = "/api/v1/members/me/two-factor";
    private const string ProfileUrl = "/api/v1/members/me";
    private const string LoginUrl = "/api/v1/auth/login";
    private static readonly Guid UnknownMemberId = Guid.Parse("44444444-4444-4444-4444-444444444444");
    private static readonly DateTimeOffset CreatedAt = new(2026, 10, 1, 9, 0, 0, TimeSpan.Zero);
    private static readonly AspNetPasswordHasher Hasher = new();

    private static Member BuildStudent(bool twoFactorEnabled = false)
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

    [Fact]
    public async Task Given_StudentWithValidPassword_When_EnablingTwoFactor_Then_Returns204AndBothFlagsTrue()
    {
        // Arrange
        var member = BuildStudent();
        await SeedAsync(member);
        AuthenticateAs(member.Id);

        // Act
        var response = await Client.PutAsJsonAsync(
            UpdateUrl, new UpdateMyTwoFactorRequest(Enabled: true, CurrentPassword: Password), Json);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await response.Content.ReadAsStringAsync()).Should().BeEmpty();

        var saved = await QueryDbAsync(db => db.Set<Member>().AsNoTracking().SingleAsync(m => m.Id == member.Id));
        saved.IsTwoFactorEnabled.Should().BeTrue();

        var profileResponse = await Client.GetAsync(ProfileUrl);
        profileResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var profile = await profileResponse.Content.ReadFromJsonAsync<GetMyProfileResponse>(Json);
        profile!.TwoFactorEnabled.Should().BeTrue();
        profile.TwoFactorRequired.Should().BeTrue();
    }

    [Fact]
    public async Task Given_FreshStudent_When_GettingProfile_Then_BothFlagsAreFalse()
    {
        // Arrange
        var member = BuildStudent();
        await SeedAsync(member);
        AuthenticateAs(member.Id);

        // Act
        var response = await Client.GetAsync(ProfileUrl);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var profile = await response.Content.ReadFromJsonAsync<GetMyProfileResponse>(Json);
        profile!.TwoFactorEnabled.Should().BeFalse();
        profile.TwoFactorRequired.Should().BeFalse();
    }

    [Fact]
    public async Task Given_StudentWithTwoFactorOn_When_Disabling_Then_Returns204AndNextLoginReturnsTokens()
    {
        // Arrange
        var member = BuildStudent(twoFactorEnabled: true);
        await SeedAsync(member);
        AuthenticateAs(member.Id);
        var emails = new CapturingEmailSender();
        await using var host = WithEmailSender(emails);

        // Act
        var response = await Client.PutAsJsonAsync(
            UpdateUrl, new UpdateMyTwoFactorRequest(Enabled: false, CurrentPassword: Password), Json);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var saved = await QueryDbAsync(db => db.Set<Member>().AsNoTracking().SingleAsync(m => m.Id == member.Id));
        saved.IsTwoFactorEnabled.Should().BeFalse();

        var profileResponse = await Client.GetAsync(ProfileUrl);
        var profile = await profileResponse.Content.ReadFromJsonAsync<GetMyProfileResponse>(Json);
        profile!.TwoFactorEnabled.Should().BeFalse();
        profile.TwoFactorRequired.Should().BeFalse();

        // A fresh login no longer asks for a code.
        var hostClient = host.CreateClient();
        var loginResponse = await hostClient.PostAsJsonAsync(LoginUrl, new LoginRequest(Email, Password), Json);
        loginResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var loginBody = await loginResponse.Content.ReadFromJsonAsync<LoginResponse>(Json);
        loginBody!.RequiresTwoFactor.Should().BeFalse();
        loginBody.Token.Should().NotBeNullOrWhiteSpace();
        emails.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_WrongPassword_When_Changing_Then_Returns400AndKeepsFlag()
    {
        // Arrange
        var member = BuildStudent(twoFactorEnabled: true);
        await SeedAsync(member);
        AuthenticateAs(member.Id);

        // Act
        var response = await Client.PutAsJsonAsync(
            UpdateUrl, new UpdateMyTwoFactorRequest(Enabled: false, CurrentPassword: "wrong-password"), Json);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem!.Code.Should().Be("Auth.InvalidCredentials");
        var saved = await QueryDbAsync(db => db.Set<Member>().AsNoTracking().SingleAsync(m => m.Id == member.Id));
        saved.IsTwoFactorEnabled.Should().BeTrue();
    }

    [Fact]
    public async Task Given_NoToken_When_Changing_Then_Returns401AndKeepsFlag()
    {
        // Arrange
        var member = BuildStudent(twoFactorEnabled: true);
        await SeedAsync(member);

        // Act
        var response = await Client.PutAsJsonAsync(
            UpdateUrl, new UpdateMyTwoFactorRequest(Enabled: false, CurrentPassword: Password), Json);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var saved = await QueryDbAsync(db => db.Set<Member>().AsNoTracking().SingleAsync(m => m.Id == member.Id));
        saved.IsTwoFactorEnabled.Should().BeTrue();
    }

    [Fact]
    public async Task Given_UnknownMember_When_Changing_Then_Returns404()
    {
        // Arrange
        AuthenticateAs(UnknownMemberId);

        // Act
        var response = await Client.PutAsJsonAsync(
            UpdateUrl, new UpdateMyTwoFactorRequest(Enabled: true, CurrentPassword: Password), Json);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem!.Code.Should().Be("Member.NotFound");
        var count = await QueryDbAsync(db => db.Set<Member>().CountAsync());
        count.Should().Be(0);
    }

    [Fact]
    public async Task Given_Admin_When_DisablingTwoFactor_Then_TwoFactorRequiredStaysTrueAndLoginStillAsks()
    {
        // Arrange
        var admin = BuildAdmin();
        await SeedAsync(admin);
        AuthenticateAs(admin.Id, "Admin");
        var emails = new CapturingEmailSender();
        await using var host = WithEmailSender(emails);

        // Act
        var response = await Client.PutAsJsonAsync(
            UpdateUrl, new UpdateMyTwoFactorRequest(Enabled: false, CurrentPassword: Password), Json);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var saved = await QueryDbAsync(db => db.Set<Member>().AsNoTracking().SingleAsync(m => m.Id == admin.Id));
        saved.IsTwoFactorEnabled.Should().BeFalse();

        var profileResponse = await Client.GetAsync(ProfileUrl);
        var profile = await profileResponse.Content.ReadFromJsonAsync<GetMyProfileResponse>(Json);
        profile!.TwoFactorEnabled.Should().BeFalse();
        profile.TwoFactorRequired.Should().BeTrue();

        // A fresh login still goes through the 2FA step for an Admin.
        var hostClient = host.CreateClient();
        var loginResponse = await hostClient.PostAsJsonAsync(LoginUrl, new LoginRequest(Email, Password), Json);
        loginResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var loginBody = await loginResponse.Content.ReadFromJsonAsync<LoginResponse>(Json);
        loginBody!.RequiresTwoFactor.Should().BeTrue();
        loginBody.ChallengeId.Should().NotBeNull();
        loginBody.Token.Should().BeNull();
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
