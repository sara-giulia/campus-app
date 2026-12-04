using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.Photos;
using CampusMarket.Api.Features.Photos;

namespace CampusMarket.Api.Features.Members.GetMyListings;

public sealed record GetMyListingsResponse(IReadOnlyList<MyListingItem> Items, int Count);

public sealed record MyListingItem(
    Guid Id,
    Guid SellerId,
    string Title,
    // Null only on a draft saved without them (a draft needs just a title).
    Category? Category,
    Condition? Condition,
    decimal? Price,
    ListingStatus Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ExpiresAt,
    // What the active reservation's buyer pays (the price agreed through an offer, or the listing's price);
    // null when the listing has no active reservation.
    decimal? ReservedPrice,
    // The active reservation, which the seller confirms as sold (POST /listings/{id}/reservations/{reservationId}/confirm);
    // null when the listing has no active reservation.
    Guid? ReservationId,
    // The cover (first photo by Position, a generated image included): its thumbnail URL when it has one,
    // otherwise the photo URL. Null when the listing has no photo; the page then shows the category illustration.
    string? CoverPhotoUrl,
    // When the paid 7-day promotion ends; null if the listing was never promoted or the previous
    // window already closed. Lets the UI show a "Promovat până la" badge instead of the promote button.
    DateTimeOffset? PromotedUntil)
{
    public static MyListingItem From(Listing listing, Photo? cover) => new(
        listing.Id,
        listing.SellerId,
        listing.Title,
        listing.Category,
        listing.Condition,
        listing.Price?.Amount,
        listing.Status,
        listing.CreatedAt,
        listing.ExpiresAt,
        listing.Reservations.FirstOrDefault(r => r.Status == ReservationStatus.Active)?.PriceFor(listing),
        listing.Reservations.FirstOrDefault(r => r.Status == ReservationStatus.Active)?.Id,
        cover is null ? null : PhotoResponse.From(cover).ThumbnailUrl,
        listing.PromotedUntil);
}
