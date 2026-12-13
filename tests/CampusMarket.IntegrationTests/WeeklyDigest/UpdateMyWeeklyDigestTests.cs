using System.Net;
using System.Net.Http.Json;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Features.Members.GetMyProfile;
using CampusMarket.Api.Features.WeeklyDigest.UpdateMyWeeklyDigest;
using CampusMarket.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using static CampusMarket.IntegrationTests.Infrastructure.TestHelpers;

namespace CampusMarket.IntegrationTests.WeeklyDigest;

public sealed class UpdateMyWeeklyDigestTests : IntegrationTestBase
{
    private const string UpdateUrl = "/api/v1/members/me/weekly-digest";
    private const string ProfileUrl = "/api/v1/members/me";
    private static readonly DateTimeOffset CreatedAt = new(2026, 10, 1, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset OptedInAt = new(2026, 10, 5, 9, 0, 0, TimeSpan.Zero);

    // Starts at the real time (the test tokens are checked against it) and stands still, so the saved period start is exact.
    private readonly ManualTimeProvider _clock = new();

    private static Member Ana(bool digestOn = false)
    {
        var member = Member.Create("Ana Popescu", "ana@student.ro", CreatedAt).Value;
        if (digestOn)
            member.SetWeeklyDigest(true, OptedInAt);
        return member;
    }

    private WebApplicationFactory<Program> WithClock() =>
        Factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(_clock);
        }));

    private Task<Member> SavedAsync(Guid id) =>
        QueryDbAsync(db => db.Set<Member>().AsNoTracking().SingleAsync(m => m.Id == id));

    [Fact]
    public async Task Given_DigestOff_When_TurningItOn_Then_Returns204AndStartsThePeriodNow()
    {
        // Arrange
        var member = Ana();
        await SeedAsync(member);
        await using var app = WithClock();
        var client = LoggedInClient(app, member.Id);

        // Act
        var response = await client.PutAsJsonAsync(UpdateUrl, new UpdateMyWeeklyDigestRequest(true), Json);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await response.Content.ReadAsStringAsync()).Should().BeEmpty();

        var saved = await SavedAsync(member.Id);
        saved.IsWeeklyDigestEnabled.Should().BeTrue();
        saved.DigestPeriodStart.Should().Be(_clock.GetUtcNow().ToMicroseconds());

        var profile = await client.GetFromJsonAsync<GetMyProfileResponse>(ProfileUrl, Json);
        profile!.WeeklyDigestEnabled.Should().BeTrue();
    }

    [Fact]
    public async Task Given_DigestAlreadyOn_When_TurningItOnAgain_Then_Returns204AndKeepsThePeriodStart()
    {
        // Arrange
        var member = Ana(digestOn: true);
        await SeedAsync(member);
        AuthenticateAs(member.Id);

        // Act
        var response = await Client.PutAsJsonAsync(UpdateUrl, new UpdateMyWeeklyDigestRequest(true), Json);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await response.Content.ReadAsStringAsync()).Should().BeEmpty();

        var saved = await SavedAsync(member.Id);
        saved.IsWeeklyDigestEnabled.Should().BeTrue();
        saved.DigestPeriodStart.Should().Be(OptedInAt);
    }

    [Fact]
    public async Task Given_DigestOn_When_TurningItOff_Then_Returns204AndClearsThePeriodStart()
    {
        // Arrange
        var member = Ana(digestOn: true);
        await SeedAsync(member);
        AuthenticateAs(member.Id);

        // Act
        var response = await Client.PutAsJsonAsync(UpdateUrl, new UpdateMyWeeklyDigestRequest(false), Json);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await response.Content.ReadAsStringAsync()).Should().BeEmpty();

        var saved = await SavedAsync(member.Id);
        saved.IsWeeklyDigestEnabled.Should().BeFalse();
        saved.DigestPeriodStart.Should().BeNull();
    }

    [Fact]
    public async Task Given_NewMember_When_GettingProfile_Then_WeeklyDigestEnabledIsFalse()
    {
        // Arrange
        var member = Ana();
        await SeedAsync(member);
        AuthenticateAs(member.Id);

        // Act
        var response = await Client.GetAsync(ProfileUrl);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var profile = await response.Content.ReadFromJsonAsync<GetMyProfileResponse>(Json);
        profile!.Id.Should().Be(member.Id);
        profile.WeeklyDigestEnabled.Should().BeFalse();

        var saved = await SavedAsync(member.Id);
        saved.IsWeeklyDigestEnabled.Should().BeFalse();
        saved.DigestPeriodStart.Should().BeNull();
    }

    [Fact]
    public async Task Given_NoToken_When_UpdatingWeeklyDigest_Then_Returns401AndChangesNothing()
    {
        // Arrange
        var member = Ana();
        await SeedAsync(member);

        // Act
        var response = await Client.PutAsJsonAsync(UpdateUrl, new UpdateMyWeeklyDigestRequest(true), Json);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem!.Code.Should().Be("Auth.Unauthorized");

        var saved = await SavedAsync(member.Id);
        saved.IsWeeklyDigestEnabled.Should().BeFalse();
        saved.DigestPeriodStart.Should().BeNull();
    }

    [Fact]
    public async Task Given_MemberDeletedAfterTheTokenWasIssued_When_UpdatingWeeklyDigest_Then_Returns404AndChangesNothing()
    {
        // Arrange: Ana gets a token, then her row is deleted; Ion stays.
        var ana = Ana();
        var other = Member.Create("Ion Ionescu", "ion@student.ro", CreatedAt).Value;
        await SeedAsync(ana, other);
        AuthenticateAs(ana.Id);
        await QueryDbAsync(db => db.Set<Member>().Where(m => m.Id == ana.Id).ExecuteDeleteAsync());

        // Act
        var response = await Client.PutAsJsonAsync(UpdateUrl, new UpdateMyWeeklyDigestRequest(true), Json);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem!.Code.Should().Be("Member.NotFound");
        var members = await QueryDbAsync(db => db.Set<Member>().AsNoTracking().ToListAsync());
        var saved = members.Should().ContainSingle().Subject;
        saved.Id.Should().Be(other.Id);
        saved.IsWeeklyDigestEnabled.Should().BeFalse();
        saved.DigestPeriodStart.Should().BeNull();
    }
}
