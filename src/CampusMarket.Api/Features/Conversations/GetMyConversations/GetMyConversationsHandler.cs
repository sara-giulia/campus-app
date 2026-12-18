using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Conversations;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Features.Members;

namespace CampusMarket.Api.Features.Conversations.GetMyConversations;

public sealed class GetMyConversationsHandler(
    IConversationRepository conversations,
    IListingRepository listings,
    IMemberRepository members)
    : IQueryHandler<GetMyConversationsQuery, GetMyConversationsResponse>
{
    public async Task<Result<GetMyConversationsResponse>> HandleAsync(GetMyConversationsQuery query, CancellationToken ct)
    {
        var mine = await conversations.GetForMemberAsync(query.MemberId, ct);
        if (mine.Count == 0)
            return new GetMyConversationsResponse([], 0);

        // The listings and the members exist: deleting one of them deletes its conversations (cascade).
        var listingIds = mine.Select(c => c.ListingId).Distinct().ToList();
        var titles = (await listings.GetByIdsAsync(listingIds, ct)).ToDictionary(l => l.Id, l => l.Title);
        var otherIds = mine.Select(c => c.OtherParticipant(query.MemberId)).Distinct().ToList();
        var people = (await members.GetByIdsAsync(otherIds, ct)).ToDictionary(m => m.Id);

        var items = mine
            .Select(c =>
            {
                // Null when an offer opened the conversation and nobody has written yet.
                var last = c.Messages.MaxBy(m => m.Number);
                var other = c.OtherParticipant(query.MemberId);
                return new MyConversationItem(
                    c.Id,
                    c.ListingId,
                    titles[c.ListingId],
                    other,
                    people[other].Name,
                    last?.Text,
                    last?.SenderId,
                    last?.IsSuspicious ?? false,
                    c.LastMessageAt,
                    c.Messages.Count,
                    c.UnreadCountFor(query.MemberId),
                    AvatarUrls.For(people[other]));
            })
            .OrderByDescending(i => i.LastMessageAt)
            .ThenBy(i => i.Id)
            .ToList();

        return new GetMyConversationsResponse(items, items.Count);
    }
}
