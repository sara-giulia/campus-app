using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Conversations;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Domain.Photos;

namespace CampusMarket.Api.Features.Members.GetMyListings;

// All listings of the logged-in member, in every status (Draft, Active, Reserved, Sold, Hidden, Expired),
// newest first. The public search shows only Active listings, so it cannot be used for this page.
// Each item carries its cover photo; the covers of all the listings come from one query.
// For a Reserved listing the item also carries the buyer's name and the conversation id with them,
// so the page can show "Rezervat de {name}" with a link to the chat.
public sealed class GetMyListingsHandler(
    IListingRepository repository,
    IPhotoRepository photos,
    IMemberRepository members,
    IConversationRepository conversations)
    : IQueryHandler<GetMyListingsQuery, GetMyListingsResponse>
{
    public async Task<Result<GetMyListingsResponse>> HandleAsync(
        GetMyListingsQuery query, CancellationToken ct)
    {
        var listings = await repository.GetAllAsync(ct);

        var mine = listings
            .Where(l => l.SellerId == query.MemberId)
            .OrderByDescending(l => l.CreatedAt)
            .ThenBy(l => l.Id)
            .ToList();

        var covers = await photos.GetCoversAsync(mine.Select(l => l.Id).ToList(), ct);

        // Active reservations only: look up the buyer's name and the (listing, buyer) conversation once.
        var activeReservations = mine
            .Select(l => (Listing: l, Reservation: l.Reservations.FirstOrDefault(r => r.Status == ReservationStatus.Active)))
            .Where(x => x.Reservation is not null)
            .ToList();

        var buyerNames = new Dictionary<Guid, string>();
        foreach (var buyerId in activeReservations.Select(x => x.Reservation!.MemberId).Distinct())
        {
            var buyer = await members.GetByIdAsync(buyerId, ct);
            if (buyer is not null)
                buyerNames[buyerId] = buyer.Name;
        }

        // One fetch of the seller's conversations is cheaper than one per reservation; the match is
        // (listingId, buyerId as the Conversation's BuyerId) because the seller is always query.MemberId.
        var sellerConversations = activeReservations.Count == 0
            ? Array.Empty<Conversation>()
            : (await conversations.GetForMemberAsync(query.MemberId, ct)).ToArray();

        // Stryker disable once Linq : GroupBy only emits keys for non-empty groups, so First and FirstOrDefault return the same conversation
        var conversationByListingAndBuyer = sellerConversations
            .GroupBy(c => (c.ListingId, c.BuyerId))
            .ToDictionary(g => g.Key, g => g.First().Id);

        var items = mine
            .Select(l =>
            {
                var reservation = l.Reservations.FirstOrDefault(r => r.Status == ReservationStatus.Active);
                string? name = null;
                Guid? conversationId = null;
                if (reservation is not null)
                {
                    buyerNames.TryGetValue(reservation.MemberId, out name);
                    if (conversationByListingAndBuyer.TryGetValue((l.Id, reservation.MemberId), out var id))
                        conversationId = id;
                }
                return MyListingItem.From(l, covers.GetValueOrDefault(l.Id), name, conversationId);
            })
            .ToList();

        return new GetMyListingsResponse(items, items.Count);
    }
}
