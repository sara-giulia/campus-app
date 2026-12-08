using System.Net;
using System.Net.Http.Json;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Features.Members.GetMembers;
using CampusMarket.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace CampusMarket.IntegrationTests.Members;

// Any logged-in member can list the members; only an Admin gets their emails (the search itself is in MemberSearchTests).
public sealed class GetMembersTests : IntegrationTestBase
{
    private const string Url = "/api/v1/members";
    private static readonly Guid AdminId = Guid.Parse("33333333-3333-3333-3333-333333333333");
    private static readonly DateTimeOffset CreatedAt = new(2026, 10, 1, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Given_TwoMembers_When_GettingMembers_Then_Returns200WithBothMembers()
    {
        // Arrange
        var ana = Member.Create("Ana Popescu", "ana@student.ro", CreatedAt).Value;
        var ion = Member.Create("Ion Ionescu", "ion@student.ro", CreatedAt).Value;
        await SeedAsync(ana, ion);
        AuthenticateAs(AdminId, "Admin");

        // Act
        var response = await Client.GetAsync(Url);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<GetMembersResponse>(Json);
        body!.Count.Should().Be(2);
        body.TotalCount.Should().Be(2);
        body.Page.Should().Be(1);
        body.PageSize.Should().Be(20);
        body.TotalPages.Should().Be(1);
        body.Items.Select(i => i.Id).Should().BeEquivalentTo(new[] { ana.Id, ion.Id });

        var count = await QueryDbAsync(db => db.Set<Member>().CountAsync());
        count.Should().Be(2);
    }

    [Fact]
    public async Task Given_EmptyDatabase_When_GettingMembers_Then_Returns200WithNoMembers()
    {
        // Arrange: the database starts empty
        AuthenticateAs(AdminId, "Admin");

        // Act
        var response = await Client.GetAsync(Url);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<GetMembersResponse>(Json);
        body!.Count.Should().Be(0);
        body.TotalCount.Should().Be(0);
        body.Page.Should().Be(1);
        body.PageSize.Should().Be(20);
        body.TotalPages.Should().Be(0);
        body.Items.Should().BeEmpty();

        var count = await QueryDbAsync(db => db.Set<Member>().CountAsync());
        count.Should().Be(0);
    }

    [Fact]
    public async Task Given_NoToken_When_GettingMembers_Then_Returns401()
    {
        // Arrange
        var ana = Member.Create("Ana Popescu", "ana@student.ro", CreatedAt).Value;
        await SeedAsync(ana);

        // Act
        var response = await Client.GetAsync(Url);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        await AssertProblemAsync(response, HttpStatusCode.Unauthorized, "Auth.Unauthorized");

        var saved = await QueryDbAsync(db => db.Set<Member>().AsNoTracking().SingleAsync());
        saved.Should().BeEquivalentTo(ana);
    }

    [Fact]
    public async Task Given_Student_When_GettingMembers_Then_Returns200WithoutEmails()
    {
        // Arrange
        var ana = Member.Create("Ana Popescu", "ana@student.ro", CreatedAt).Value;
        var ion = Member.Create("Ion Ionescu", "ion@student.ro", CreatedAt).Value;
        await SeedAsync(ana, ion);
        AuthenticateAs(ion.Id);

        // Act
        var response = await Client.GetAsync(Url);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        // The email property is left out of the JSON, and no address appears anywhere.
        var raw = await response.Content.ReadAsStringAsync();
        raw.Should().NotContain("\"email\"");
        raw.Should().NotContain("ana@student.ro");
        raw.Should().NotContain("ion@student.ro");

        var body = System.Text.Json.JsonSerializer.Deserialize<GetMembersResponse>(raw, Json);
        body!.TotalCount.Should().Be(2);
        body.Items.Select(i => i.Id).Should().Equal(ana.Id, ion.Id);
        body.Items.Should().OnlyContain(i => i.Email == null);

        var count = await QueryDbAsync(db => db.Set<Member>().CountAsync());
        count.Should().Be(2);
        var saved = await QueryDbAsync(db => db.Set<Member>().AsNoTracking().SingleAsync(m => m.Id == ana.Id));
        saved.Should().BeEquivalentTo(ana);
    }

    // The body never contains a member's email: only the ProblemDetails of the authorization middleware.
    private static async Task AssertProblemAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");

        var raw = await response.Content.ReadAsStringAsync();
        raw.Should().NotContain("ana@student.ro");

        var problem = System.Text.Json.JsonSerializer.Deserialize<ProblemResponse>(raw, Json);
        problem!.Status.Should().Be((int)status);
        problem.Code.Should().Be(code);
        problem.Instance.Should().Be(Url);
        problem.TraceId.Should().NotBeEmpty();
    }
}
