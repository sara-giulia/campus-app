using CampusMarket.Api.Domain.Listings;

namespace CampusMarket.Api.Features.Members.GetPublicProfile;

// Public data only: no email, no role.
public sealed record GetPublicProfileResponse(
    Guid Id,
    string Name,
    DateTimeOffset MemberSince,
    double? AverageRating,
    int ReviewCount,
    IReadOnlyList<PublicListingItem> ActiveListings,
    string? AvatarUrl,
    // See Member.IsStudentVerified: true for Admins and for a university-domain email. The frontend renders
    // a "Verificat" badge next to the name when it is true.
    bool StudentVerified = false);

// What a listing card needs. CoverPhotoUrl: the cover's thumbnail URL (first photo by Position, a generated
// image included), or null when the listing has no photo; the page then shows the category illustration.
public sealed record PublicListingItem(
    Guid Id,
    string Title,
    decimal Price,
    Category? Category,
    Condition? Condition,
    string? CoverPhotoUrl);
