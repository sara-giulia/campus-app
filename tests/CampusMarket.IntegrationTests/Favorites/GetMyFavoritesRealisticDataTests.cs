using System.Net;
using System.Net.Http.Json;
using CampusMarket.Api.Domain.Blocks;
using CampusMarket.Api.Domain.Favorites;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Features.Favorites.GetMyFavorites;
using CampusMarket.IntegrationTests.Infrastructure;
using FluentAssertions;
using static CampusMarket.IntegrationTests.Offers.OfferTestData;

namespace CampusMarket.IntegrationTests.Favorites;

// Several sellers and listings: blocked and suspended sellers, Hidden and Expired listings and other
// members' favorites stay out of the list and of the total; the paging still works on what is left.
public sealed class GetMyFavoritesRealisticDataTests : IntegrationTestBase
{
    [Fact]
    public async Task Given_MixedFavorites_When_GettingMyFavorites_Then_Returns200WithOnlyVisibleOnesAndRightTotalOnEachPage()
    {
        // Arrange
        var me = NewMember("Ana Popescu", "ana@student.ro");
        var seller = NewMember("Ion Ionescu", "ion@student.ro");
        var blockedSeller = NewMember("Dan Popa", "dan@student.ro");
        var suspendedSeller = NewMember("Maria Ionescu", "maria@student.ro");
        suspendedSeller.Suspend(seller.Id, "spam", null, CreatedAt);
        var stranger = NewMember("Radu Vlad", "radu@student.ro");

        var shown1 = ActiveListing(seller.Id, "Algebra");
        var shown2 = ActiveListing(seller.Id, "Fizica");
        var shown3 = ActiveListing(seller.Id, "Chimie");
        var reserved = ActiveListing(seller.Id, "Rezervat");
        reserved.Reserve(stranger.Id, CreatedAt);
        var hidden = ActiveListing(seller.Id, "Ascuns");
        var expired = ActiveListing(seller.Id, "Expirat");
        var fromBlocked = ActiveListing(blockedSeller.Id, "De la blocat");
        var fromSuspended = ActiveListing(suspendedSeller.Id, "De la suspendat");
        var notSaved = ActiveListing(seller.Id, "Nesalvat");
        var saved = new[] { shown1, shown2, shown3, reserved, hidden, expired, fromBlocked, fromSuspended };
        var favorites = saved
            .Select((l, i) => Favorite.Create(me.Id, l, CreatedAt.AddMinutes(i + 1)).Value)
            .Append(Favorite.Create(stranger.Id, notSaved, CreatedAt.AddMinutes(30)).Value)
            .ToArray();
        hidden.Hide();
        expired.Expire(DateTimeOffset.UtcNow.AddDays(31));
        await SeedAsync([me, seller, blockedSeller, suspendedSeller, stranger,
            .. saved, notSaved, .. favorites, MemberBlock.Create(me.Id, blockedSeller.Id, CreatedAt).Value]);
        AuthenticateAs(me.Id);

        // Act
        var first = await Client.GetAsync("/api/v1/members/me/favorites?page=1&pageSize=2");
        var second = await Client.GetAsync("/api/v1/members/me/favorites?page=2&pageSize=2");

        // Assert
        first.StatusCode.Should().Be(HttpStatusCode.OK);
        var firstBody = await first.Content.ReadFromJsonAsync<GetMyFavoritesResponse>(Json);
        var secondBody = await second.Content.ReadFromJsonAsync<GetMyFavoritesResponse>(Json);
        firstBody!.Items.Select(i => i.ListingId).Should().Equal(reserved.Id, shown3.Id);
        firstBody.Items[0].Status.Should().Be(ListingStatus.Reserved);
        firstBody.TotalCount.Should().Be(4);
        secondBody!.Items.Select(i => i.ListingId).Should().Equal(shown2.Id, shown1.Id);
        secondBody.Count.Should().Be(2);
        secondBody.TotalCount.Should().Be(4);
    }
}
