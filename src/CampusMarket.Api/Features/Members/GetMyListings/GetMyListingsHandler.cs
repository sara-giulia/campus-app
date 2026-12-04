using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.Photos;

namespace CampusMarket.Api.Features.Members.GetMyListings;

// All listings of the logged-in member, in every status (Draft, Active, Reserved, Sold, Hidden, Expired),
// newest first. The public search shows only Active listings, so it cannot be used for this page.
// Each item carries its cover photo; the covers of all the listings come from one query.
public sealed class GetMyListingsHandler(IListingRepository repository, IPhotoRepository photos)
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

        var items = mine
            .Select(l => MyListingItem.From(l, covers.GetValueOrDefault(l.Id)))
            .ToList();

        return new GetMyListingsResponse(items, items.Count);
    }
}
