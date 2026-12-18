using System.Net;
using System.Net.Http.Json;
using CampusMarket.Api.Domain.Conversations;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Features.Conversations.GetMyConversations;
using CampusMarket.IntegrationTests.Infrastructure;
using FluentAssertions;
using static CampusMarket.IntegrationTests.Offers.OfferTestData;

namespace CampusMarket.IntegrationTests.Conversations;

// Several members, listings and conversations: only the caller's conversations come back, with the right
// listing title and the right other participant.
public sealed class GetMyConversationsRealisticDataTests : IntegrationTestBase
{
    [Fact]
    public async Task Given_ManyMembersListingsAndConversations_When_GettingMyConversations_Then_Returns200WithOnlyMineAndTheirOwnDetails()
    {
        // Arrange
        var ana = NewMember("Ana Popescu", "ana@student.ro");
        var ion = NewMember("Ion Ionescu", "ion@student.ro");
        var maria = NewMember("Maria Ionescu", "maria@student.ro");
        var dan = NewMember("Dan Popa", "dan@student.ro");
        var radu = NewMember("Radu Vlad", "radu@student.ro");
        var ionBook = ActiveListing(ion.Id, "Manual POO");
        var mariaCoat = ActiveListing(maria.Id, "Halat laborator");
        var anaCalculator = ActiveListing(ana.Id, "Calculator stiintific");
        var danDesk = ActiveListing(dan.Id, "Birou");

        var asBuyer = Conversation.Start(ana.Id, ionBook, "Mai e disponibil?", CreatedAt).Value;
        var asBuyerToo = Conversation.Start(ana.Id, mariaCoat, "Ce marime?", CreatedAt.AddMinutes(7)).Value;
        var asSeller = Conversation.Start(dan.Id, anaCalculator, "Faci reducere?", CreatedAt.AddMinutes(3)).Value;
        var others = Conversation.Start(radu.Id, danDesk, "Salut", CreatedAt.AddMinutes(20)).Value;
        var othersToo = Conversation.Start(radu.Id, ionBook, "Pret final?", CreatedAt.AddMinutes(21)).Value;
        await SeedAsync(ana, ion, maria, dan, radu, ionBook, mariaCoat, anaCalculator, danDesk,
            asBuyer, asBuyerToo, asSeller, others, othersToo);
        AuthenticateAs(ana.Id);

        // Act
        var response = await Client.GetAsync("/api/v1/members/me/conversations");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<GetMyConversationsResponse>(Json);
        body!.Count.Should().Be(3);
        body.Items.Select(i => (i.Id, i.ListingId, i.ListingTitle, i.OtherMemberId, i.OtherMemberName)).Should().Equal(
            (asBuyerToo.Id, mariaCoat.Id, "Halat laborator", maria.Id, "Maria Ionescu"),
            (asSeller.Id, anaCalculator.Id, "Calculator stiintific", dan.Id, "Dan Popa"),
            (asBuyer.Id, ionBook.Id, "Manual POO", ion.Id, "Ion Ionescu"));
    }
}
