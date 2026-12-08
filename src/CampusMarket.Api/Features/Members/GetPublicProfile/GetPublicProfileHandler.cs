using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Domain.Photos;
using CampusMarket.Api.Domain.Reviews;
using CampusMarket.Api.Features.Photos;

namespace CampusMarket.Api.Features.Members.GetPublicProfile;

public sealed class GetPublicProfileHandler(
    IMemberRepository members,
    IListingRepository listings,
    IReviewRepository reviews,
    IPhotoRepository photos,
    TimeProvider timeProvider)
    : IQueryHandler<GetPublicProfileQuery, GetPublicProfileResponse>
{
    public async Task<Result<GetPublicProfileResponse>> HandleAsync(GetPublicProfileQuery query, CancellationToken ct)
    {
        var member = await members.GetByIdAsync(query.MemberId, ct);
        // A suspended member's profile is "not found" for everyone but an Admin, while the suspension lasts.
        if (member is null || (!query.IsAdmin && member.IsSuspended(timeProvider.GetUtcNow())))
            return Result<GetPublicProfileResponse>.Failure(
                Error.NotFound("Member.NotFound", $"Member '{query.MemberId}' was not found."));

        // Only what anyone may see: the member's Active listings, newest first.
        var mine = (await listings.GetAllAsync(ct))
            .Where(l => l.SellerId == member.Id && l.Status == ListingStatus.Active)
            .OrderByDescending(l => l.CreatedAt)
            .ThenBy(l => l.Id)
            .ToList();

        // The covers of all the listings come from one query.
        var covers = await photos.GetCoversAsync(mine.Select(l => l.Id).ToList(), ct);
        var active = mine
            .Select(l =>
            {
                var cover = covers.GetValueOrDefault(l.Id);
                return new PublicListingItem(
                    l.Id, l.Title, l.Price!.Amount, l.Category, l.Condition,
                    cover is null ? null : PhotoResponse.From(cover).ThumbnailUrl);
            })
            .ToList();

        var memberReviews = await reviews.GetBySellerAsync(member.Id, ct);
        double? average = memberReviews.Count == 0 ? null : Math.Round(memberReviews.Average(r => r.Rating), 2);

        return new GetPublicProfileResponse(
            member.Id, member.Name, member.CreatedAt, average, memberReviews.Count, active, AvatarUrls.For(member));
    }
}