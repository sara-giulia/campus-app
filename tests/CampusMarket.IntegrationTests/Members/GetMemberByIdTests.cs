using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Features.Members.GetMemberById;
using CampusMarket.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace CampusMarket.IntegrationTests.Members;

// The email of a member is returned only to the member themself and to an Admin (OWASP data exposure fix).
// For anyone else, a logged-in member or an anonymous caller, the "email" property is absent from the JSON.
public sealed class GetMemberByIdTests : IntegrationTestBase
{
    private static readonly Guid OtherStudentId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid AdminId = Guid.Parse("33333333-3333-3333-3333-333333333333");
    private static readonly DateTimeOffset CreatedAt = new(2026, 10, 1, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Given_ExistingMember_When_GettingMember_Then_Returns200WithMember()
    {
        // Arrange: the member asks for their own profile
        var member = Member.Create("Ana Popescu", "ana@student.ro", CreatedAt).Value;
        await SeedAsync(member);
        AuthenticateAs(member.Id);

        // Act
        var response = await Client.GetAsync($"/api/v1/members/{member.Id}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<GetMemberByIdResponse>(Json);
        body.Should().Be(new GetMemberByIdResponse(member.Id, "Ana Popescu", "ana@student.ro", CreatedAt, null));

        var saved = await QueryDbAsync(db => db.Set<Member>().AsNoTracking().SingleAsync());
        saved.Should().BeEquivalentTo(member);
    }

    [Fact]
    public async Task Given_Admin_When_GettingMember_Then_Returns200WithEmail()
    {
        // Arrange
        var member = Member.Create("Ana Popescu", "ana@student.ro", CreatedAt).Value;
        await SeedAsync(member);
        AuthenticateAs(AdminId, "Admin");

        // Act
        var response = await Client.GetAsync($"/api/v1/members/{member.Id}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<GetMemberByIdResponse>(Json);
        body.Should().Be(new GetMemberByIdResponse(member.Id, "Ana Popescu", "ana@student.ro", CreatedAt, null));

        var saved = await QueryDbAsync(db => db.Set<Member>().AsNoTracking().SingleAsync());
        saved.Should().BeEquivalentTo(member);
    }

    [Fact]
    public async Task Given_OtherMember_When_GettingMember_Then_Returns200WithoutEmail()
    {
        // Arrange
        var member = Member.Create("Ana Popescu", "ana@student.ro", CreatedAt).Value;
        await SeedAsync(member);
        AuthenticateAs(OtherStudentId);

        // Act
        var response = await Client.GetAsync($"/api/v1/members/{member.Id}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        await AssertBodyWithoutEmailAsync(response, member);

        var saved = await QueryDbAsync(db => db.Set<Member>().AsNoTracking().SingleAsync());
        saved.Should().BeEquivalentTo(member);
    }

    [Fact]
    public async Task Given_Anonymous_When_GettingMember_Then_Returns200WithoutEmail()
    {
        // Arrange: no token
        var member = Member.Create("Ana Popescu", "ana@student.ro", CreatedAt).Value;
        await SeedAsync(member);

        // Act
        var response = await Client.GetAsync($"/api/v1/members/{member.Id}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        await AssertBodyWithoutEmailAsync(response, member);

        var saved = await QueryDbAsync(db => db.Set<Member>().AsNoTracking().SingleAsync());
        saved.Should().BeEquivalentTo(member);
    }

    [Fact]
    public async Task Given_UnknownId_When_GettingMember_Then_Returns404()
    {
        // Arrange
        var member = Member.Create("Ana Popescu", "ana@student.ro", CreatedAt).Value;
        await SeedAsync(member);

        // Act
        var response = await Client.GetAsync($"/api/v1/members/{Guid.NewGuid()}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);

        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem!.Code.Should().Be("Member.NotFound");
        var saved = await QueryDbAsync(db => db.Set<Member>().AsNoTracking().SingleAsync());
        saved.Should().BeEquivalentTo(member);
    }

    // The "email" property must be absent from the JSON (not only null), and the email must not appear anywhere.
    private static async Task AssertBodyWithoutEmailAsync(HttpResponseMessage response, Member member)
    {
        var raw = await response.Content.ReadAsStringAsync();
        raw.Should().NotContain("ana@student.ro");

        using var document = JsonDocument.Parse(raw);
        document.RootElement.TryGetProperty("email", out _).Should().BeFalse();

        var body = JsonSerializer.Deserialize<GetMemberByIdResponse>(raw, Json);
        body.Should().Be(new GetMemberByIdResponse(member.Id, "Ana Popescu", null, CreatedAt, null));
    }
}
