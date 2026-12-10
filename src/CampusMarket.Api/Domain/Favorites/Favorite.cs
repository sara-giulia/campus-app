using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Listings;

namespace CampusMarket.Api.Domain.Favorites;

// A member saved someone else's listing to find it again later.
// A member has at most one favorite per listing (unique index in the database).
public sealed class Favorite
{
    public Guid Id { get; private set; }
    public Guid MemberId { get; private set; }
    public Guid ListingId { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    // The listing's price the member last saw from us: when they saved it, then in each weekly digest.
    // The digest compares it with the price now to show the favorites whose price changed.
    public decimal? KnownPrice { get; private set; }

    private Favorite() { }

    // Returns the price the member knew when the listing's price is different now, and remembers
    // the new one; null when nothing changed (or there was no price to compare with).
    public decimal? TakePriceChange(decimal currentPrice)
    {
        var known = KnownPrice;
        if (known == currentPrice)
            return null;

        KnownPrice = currentPrice;
        return known;
    }

    public static Result<Favorite> Create(Guid memberId, Listing listing, DateTimeOffset createdAt)
    {
        if (memberId == Guid.Empty)
            return Result<Favorite>.Failure(
                Error.Validation("Favorite.MemberEmpty", "Member id must not be empty."));

        if (listing.SellerId == memberId)
            return Result<Favorite>.Failure(
                Error.Validation("Favorite.OwnListing", "A seller cannot add their own listing to favorites."));

        // A draft is not public yet, a hidden listing was taken down by an Admin and an expired one left
        // the search until its seller renews it, so none of them can be saved.
        if (listing.Status is ListingStatus.Draft or ListingStatus.Hidden or ListingStatus.Expired)
            return Result<Favorite>.Failure(
                Error.Validation("Favorite.ListingNotAvailable", "Only a published listing can be added to favorites."));

        return new Favorite
        {
            Id = Guid.NewGuid(),
            MemberId = memberId,
            ListingId = listing.Id,
            CreatedAt = createdAt,
            // Only a published listing gets here, and a published listing always has a price.
            KnownPrice = listing.Price!.Amount
        };
    }
}
