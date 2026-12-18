using System.Net;
using System.Net.Http.Json;
using CampusMarket.Api.Domain.Blocks;
using CampusMarket.Api.Features.Blocks.GetMyBlocked;
using CampusMarket.IntegrationTests.Infrastructure;
using FluentAssertions;
using static CampusMarket.IntegrationTests.Offers.OfferTestData;

namespace CampusMarket.IntegrationTests.Blocks;

// Several members and blocks: only the members the caller blocked come back, with their own names.
public sealed class GetMyBlockedRealisticDataTests : IntegrationTestBase
{
    [Fact]
    public async Task Given_ManyMembersAndBlocksOfOthers_When_GettingMyBlocked_Then_Returns200WithOnlyMyBlockedNewestFirst()
    {
        // Arrange
        var ion = NewMember("Ion Ionescu", "ion@student.ro");
        var ana = NewMember("Ana Popescu", "ana@student.ro");
        var maria = NewMember("Maria Ionescu", "maria@student.ro");
        var dan = NewMember("Dan Popa", "dan@student.ro");
        var radu = NewMember("Radu Vlad", "radu@student.ro");
        await SeedAsync(ion, ana, maria, dan, radu,
            MemberBlock.Create(ion.Id, ana.Id, CreatedAt).Value,
            MemberBlock.Create(ion.Id, radu.Id, CreatedAt.AddMinutes(8)).Value,
            MemberBlock.Create(ion.Id, dan.Id, CreatedAt.AddMinutes(4)).Value,
            MemberBlock.Create(maria.Id, ana.Id, CreatedAt.AddMinutes(9)).Value,
            MemberBlock.Create(dan.Id, ion.Id, CreatedAt.AddMinutes(10)).Value);
        AuthenticateAs(ion.Id);

        // Act
        var response = await Client.GetAsync("/api/v1/members/me/blocked");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<GetMyBlockedResponse>(Json);
        body!.Items.Select(i => (i.MemberId, i.Name)).Should().Equal(
            (radu.Id, "Radu Vlad"),
            (dan.Id, "Dan Popa"),
            (ana.Id, "Ana Popescu"));
    }
}
