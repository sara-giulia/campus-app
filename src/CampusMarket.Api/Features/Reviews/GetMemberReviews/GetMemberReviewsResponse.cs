using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Domain.Reviews;
using CampusMarket.Api.Features.Members;

namespace CampusMarket.Api.Features.Reviews.GetMemberReviews;

// AverageRating is over all the reviews of the member (not only the page), with two decimals,
// and null when the member has no reviews yet. ReviewCount is the number of all their reviews.
public sealed record GetMemberReviewsResponse(
    Guid MemberId,
    double? AverageRating,
    int ReviewCount,
    IReadOnlyList<MemberReviewItem> Items,
    int Count,
    int Page,
    int PageSize);

public sealed record MemberReviewItem(
    Guid Id,
    Guid ListingId,
    Guid ReviewerId,
    int Rating,
    string? Comment,
    DateTimeOffset CreatedAt,
    // The reviewer as shown next to the review; null only when the reviewer no longer exists.
    string? ReviewerName,
    string? ReviewerAvatarUrl)
{
    public static MemberReviewItem From(Review review, Member? reviewer) => new(
        review.Id,
        review.ListingId,
        review.ReviewerId,
        review.Rating,
        review.Comment,
        review.CreatedAt,
        reviewer?.Name,
        AvatarUrls.For(reviewer));
}
