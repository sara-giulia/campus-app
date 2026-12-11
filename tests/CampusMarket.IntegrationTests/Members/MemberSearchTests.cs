using System.Net;
using System.Net.Http.Json;
using CampusMarket.Api.Domain.Blocks;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Features.Members.GetMembers;
using CampusMarket.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace CampusMarket.IntegrationTests.Members;

// GET /api/v1/members?q=&page=&pageSize=&sort=: a member searches by name and does not see the suspended members
// or the ones they blocked; an Admin also searches by email and sees everyone. Filtered, sorted and paged in PostgreSQL.
public sealed class MemberSearchTests : IntegrationTestBase
{
    private const string Url = "/api/v1/members";
    private static readonly Guid AdminId = Guid.Parse("33333333-3333-3333-3333-333333333333");
    private static readonly DateTimeOffset CreatedAt = new(2026, 10, 1, 9, 0, 0, TimeSpan.Zero);

    private readonly Member _caller = Member.Create("Elena Radu", "elena@student.ro", CreatedAt).Value;
    private readonly Member _ana = Member.Create("Ana Popescu", "ana@student.ro", CreatedAt.AddDays(1)).Value;
    private readonly Member _bogdan = Member.Create("Bogdan Ana", "bogdan@student.ro", CreatedAt.AddDays(2)).Value;
    private readonly Member _ion = Member.Create("Ion Ionescu", "ion@student.ro", CreatedAt.AddDays(3)).Value;

    [Fact]
    public async Task Given_QueryInCapitals_When_StudentSearches_Then_Returns200WithNamesContainingIt()
    {
        // Arrange
        await SeedAsync(_caller, _ana, _bogdan, _ion);
        AuthenticateAs(_caller.Id);

        // Act
        var response = await Client.GetAsync($"{Url}?q=ANA");

        // Assert
        var body = await ReadOkAsync(response);
        body.Items.Select(i => i.Id).Should().Equal(_ana.Id, _bogdan.Id);
        body.TotalCount.Should().Be(2);
        body.Items.Should().OnlyContain(i => i.Email == null);

        await AssertMembersUnchangedAsync(4);
    }

    [Fact]
    public async Task Given_PartOfEmail_When_StudentSearches_Then_Returns200WithNoMembers()
    {
        // Arrange
        await SeedAsync(_caller, _ana, _bogdan, _ion);
        AuthenticateAs(_caller.Id);

        // Act
        var response = await Client.GetAsync($"{Url}?q=ion@student");

        // Assert
        var body = await ReadOkAsync(response);
        body.Items.Should().BeEmpty();
        body.TotalCount.Should().Be(0);
        body.TotalPages.Should().Be(0);

        await AssertMembersUnchangedAsync(4);
    }

    [Fact]
    public async Task Given_SuspendedAndBlockedMembers_When_StudentSearches_Then_LeavesThemOutButKeepsTheBlocker()
    {
        // Arrange: Ana is suspended, the caller blocked Bogdan, Ion blocked the caller
        await SeedSuspendedAndBlocksAsync();
        AuthenticateAs(_caller.Id);

        // Act
        var response = await Client.GetAsync(Url);

        // Assert
        var body = await ReadOkAsync(response);
        body.Items.Select(i => i.Id).Should().Equal(_caller.Id, _ion.Id);
        body.TotalCount.Should().Be(2);

        await AssertMembersUnchangedAsync(4);
    }

    [Fact]
    public async Task Given_PartOfEmail_When_AdminSearches_Then_Returns200WithThatMemberAndEmail()
    {
        // Arrange
        await SeedAsync(_caller, _ana, _bogdan, _ion);
        AuthenticateAs(AdminId, "Admin");

        // Act
        var response = await Client.GetAsync($"{Url}?q=ion@student");

        // Assert
        var body = await ReadOkAsync(response);
        body.Items.Should().ContainSingle();
        body.Items[0].Id.Should().Be(_ion.Id);
        body.Items[0].Email.Should().Be("ion@student.ro");

        await AssertMembersUnchangedAsync(4);
    }

    [Fact]
    public async Task Given_SuspendedAndBlockedMembers_When_AdminSearches_Then_Returns200WithEveryoneAndTheirEmails()
    {
        // Arrange
        await SeedSuspendedAndBlocksAsync();
        AuthenticateAs(AdminId, "Admin");

        // Act
        var response = await Client.GetAsync(Url);

        // Assert
        var body = await ReadOkAsync(response);
        body.Items.Select(i => i.Id).Should().Equal(_ana.Id, _bogdan.Id, _caller.Id, _ion.Id);
        body.Items.Select(i => i.Email).Should().Equal(
            "ana@student.ro", "bogdan@student.ro", "elena@student.ro", "ion@student.ro");

        await AssertMembersUnchangedAsync(4);
    }

    [Theory]
    [InlineData("100%25", "Reducere 100%")]
    [InlineData("a_M", "Ana_Maria")]
    public async Task Given_WildcardCharacter_When_Searching_Then_MatchesItLiterally(string query, string expectedName)
    {
        // Arrange: without escaping, "100%" would also match "Reducere 1000" and "a_M" would match "AnaXMaria"
        var percent = Member.Create("Reducere 100%", "reducere@student.ro", CreatedAt).Value;
        var thousand = Member.Create("Reducere 1000", "mie@student.ro", CreatedAt).Value;
        var underscore = Member.Create("Ana_Maria", "ana.maria@student.ro", CreatedAt).Value;
        var letter = Member.Create("AnaXMaria", "anax@student.ro", CreatedAt).Value;
        await SeedAsync(percent, thousand, underscore, letter);
        AuthenticateAs(AdminId, "Admin");

        // Act
        var response = await Client.GetAsync($"{Url}?q={query}");

        // Assert
        var body = await ReadOkAsync(response);
        body.Items.Select(i => i.Name).Should().Equal(expectedName);

        await AssertMembersUnchangedAsync(4, percent);
    }

    [Theory]
    [InlineData("name", "Ana Popescu", "Bogdan Ana", "Ion Ionescu")]
    [InlineData("name_desc", "Ion Ionescu", "Bogdan Ana", "Ana Popescu")]
    [InlineData("newest", "Bogdan Ana", "Ion Ionescu", "Ana Popescu")]
    [InlineData("oldest", "Ana Popescu", "Ion Ionescu", "Bogdan Ana")]
    public async Task Given_ThreeMembers_When_SearchingWithSort_Then_ReturnsThemInThatOrder(
        string sort, string first, string second, string third)
    {
        // Arrange: the order by date (Ana, Ion, Bogdan) differs from the order by name
        var ana = Member.Create("Ana Popescu", "ana@student.ro", CreatedAt).Value;
        var ion = Member.Create("Ion Ionescu", "ion@student.ro", CreatedAt.AddDays(1)).Value;
        var bogdan = Member.Create("Bogdan Ana", "bogdan@student.ro", CreatedAt.AddDays(2)).Value;
        await SeedAsync(ana, ion, bogdan);
        AuthenticateAs(AdminId, "Admin");
        var idsByName = new[] { ana, ion, bogdan }.ToDictionary(m => m.Name, m => m.Id);

        // Act
        var response = await Client.GetAsync($"{Url}?sort={sort}");

        // Assert
        var body = await ReadOkAsync(response);
        body.Items.Select(i => i.Id).Should().Equal(idsByName[first], idsByName[second], idsByName[third]);
        body.Items.Select(i => i.MemberSince).Should().BeEquivalentTo(new[] { ana, ion, bogdan }.Select(m => m.CreatedAt));

        await AssertMembersUnchangedAsync(3, ana);
    }

    [Theory]
    [InlineData("name")]
    [InlineData("name_desc")]
    public async Task Given_EqualNames_When_SearchingByName_Then_OrdersThemById(string sort)
    {
        // Arrange
        var first = Member.Create("Ana Popescu", "ana1@student.ro", CreatedAt).Value;
        var second = Member.Create("Ana Popescu", "ana2@student.ro", CreatedAt).Value;
        var third = Member.Create("Ana Popescu", "ana3@student.ro", CreatedAt).Value;
        await SeedAsync(first, second, third);
        AuthenticateAs(AdminId, "Admin");

        // PostgreSQL compares uuids byte by byte, the same order as their text compared ordinally.
        var expected = new[] { first.Id, second.Id, third.Id }
            .OrderBy(id => id.ToString(), StringComparer.Ordinal)
            .ToList();

        // Act
        var response = await Client.GetAsync($"{Url}?sort={sort}");

        // Assert
        var body = await ReadOkAsync(response);
        body.Items.Select(i => i.Id).Should().Equal(expected);

        await AssertMembersUnchangedAsync(3, first);
    }

    [Fact]
    public async Task Given_FiveMembers_When_GettingLastPage_Then_Returns200WithOneMemberAndTotals()
    {
        // Arrange
        var members = await SeedFiveMembersAsync();
        AuthenticateAs(AdminId, "Admin");

        // Act
        var response = await Client.GetAsync($"{Url}?q=Membru&page=3&pageSize=2");

        // Assert
        var body = await ReadOkAsync(response);
        body.Items.Select(i => i.Id).Should().Equal(members[4].Id);
        body.Count.Should().Be(1);
        body.TotalCount.Should().Be(5);
        body.Page.Should().Be(3);
        body.PageSize.Should().Be(2);
        body.TotalPages.Should().Be(3);

        await AssertMembersUnchangedAsync(5, members[0]);
    }

    [Fact]
    public async Task Given_FiveMembers_When_GettingPageAfterTheLast_Then_Returns200WithNoMembersAndSameTotals()
    {
        // Arrange
        var members = await SeedFiveMembersAsync();
        AuthenticateAs(AdminId, "Admin");

        // Act
        var response = await Client.GetAsync($"{Url}?q=Membru&page=4&pageSize=2");

        // Assert
        var body = await ReadOkAsync(response);
        body.Items.Should().BeEmpty();
        body.Count.Should().Be(0);
        body.TotalCount.Should().Be(5);
        body.Page.Should().Be(4);
        body.PageSize.Should().Be(2);
        body.TotalPages.Should().Be(3);

        await AssertMembersUnchangedAsync(5, members[0]);
    }

    [Theory]
    [InlineData("page=0", "Members.InvalidPage")]
    [InlineData("pageSize=0", "Members.InvalidPageSize")]
    [InlineData("pageSize=101", "Members.InvalidPageSize")]
    [InlineData("sort=abc", "Members.InvalidSort")]
    public async Task Given_InvalidParameter_When_Searching_Then_Returns400(string parameter, string code)
    {
        // Arrange
        await SeedAsync(_caller, _ana);
        AuthenticateAs(_caller.Id);

        // Act
        var response = await Client.GetAsync($"{Url}?{parameter}");

        // Assert
        await AssertValidationErrorAsync(response, code);

        await AssertMembersUnchangedAsync(2);
    }

    [Fact]
    public async Task Given_QueryOf101Characters_When_Searching_Then_Returns400()
    {
        // Arrange
        await SeedAsync(_caller, _ana);
        AuthenticateAs(_caller.Id);

        // Act
        var response = await Client.GetAsync($"{Url}?q={new string('a', 101)}");

        // Assert
        await AssertValidationErrorAsync(response, "Members.QueryTooLong");

        await AssertMembersUnchangedAsync(2);
    }

    [Fact]
    public async Task Given_QueryOf100CharactersWithSpacesAround_When_Searching_Then_Returns200()
    {
        // Arrange: the spaces are trimmed, so the 100 letters are within the limit and match the long name
        var longName = Member.Create(new string('a', 100), "lung@student.ro", CreatedAt).Value;
        await SeedAsync(_caller, _ana, longName);
        AuthenticateAs(_caller.Id);

        // Act
        var response = await Client.GetAsync($"{Url}?q=%20%20{new string('a', 100)}%20%20");

        // Assert
        var body = await ReadOkAsync(response);
        body.Items.Select(i => i.Id).Should().Equal(longName.Id);

        await AssertMembersUnchangedAsync(3);
    }

    // The caller, Ana suspended for good, a block caller -> Bogdan and a block Ion -> caller.
    private async Task SeedSuspendedAndBlocksAsync()
    {
        _ana.Suspend(AdminId, "Spam repetat", null, CreatedAt);
        await SeedAsync(
            _caller, _ana, _bogdan, _ion,
            MemberBlock.Create(_caller.Id, _bogdan.Id, CreatedAt).Value,
            MemberBlock.Create(_ion.Id, _caller.Id, CreatedAt).Value);
    }

    // "Membru 1" .. "Membru 5", in name order.
    private async Task<List<Member>> SeedFiveMembersAsync()
    {
        var members = Enumerable.Range(1, 5)
            .Select(i => Member.Create($"Membru {i}", $"membru{i}@student.ro", CreatedAt).Value)
            .ToList();
        await SeedAsync([.. members]);
        return members;
    }

    private static async Task<GetMembersResponse> ReadOkAsync(HttpResponseMessage response)
    {
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<GetMembersResponse>(Json);
        return body!;
    }

    private static async Task AssertValidationErrorAsync(HttpResponseMessage response, string code)
    {
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem!.Code.Should().Be(code);
    }

    // A search never changes the members: same count, and the given member (Ana by default) as it was seeded.
    private async Task AssertMembersUnchangedAsync(int count, Member? member = null)
    {
        var expected = member ?? _ana;
        (await QueryDbAsync(db => db.Set<Member>().CountAsync())).Should().Be(count);
        var saved = await QueryDbAsync(db => db.Set<Member>().AsNoTracking().SingleAsync(m => m.Id == expected.Id));
        saved.Should().BeEquivalentTo(expected);
    }
}
