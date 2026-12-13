using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Push;
using CampusMarket.Api.Domain.Blocks;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Domain.Notifications;
using CampusMarket.Api.Domain.SavedSearches;
using CampusMarket.Api.Features.Push;

namespace CampusMarket.Api.Features.SavedSearches.CheckSavedSearches;

// Looks for the listings each saved search finds now and has not matched before. Each one is recorded as
// a match and announced with an in-app notification (the unit of work also sends it live, over SSE).
// A listing found by several searches of the same member gives one notification. After the commit, every
// member who got something also gets one Web Push (when they turned it on). The searches of a suspended
// member are skipped, so nothing is recorded for them while the suspension lasts.
public sealed class CheckSavedSearchesHandler(
    ISavedSearchRepository savedSearches,
    IListingRepository listings,
    IMemberRepository members,
    IMemberBlockRepository blocks,
    INotificationRepository notifications,
    IUnitOfWork unitOfWork,
    PushNotifier push,
    TimeProvider timeProvider)
    : ICommandHandler<CheckSavedSearchesCommand, int>
{
    public async Task<Result<int>> HandleAsync(CheckSavedSearchesCommand command, CancellationToken ct)
    {
        var now = timeProvider.GetUtcNow();
        var suspendedIds = await members.GetSuspendedIdsAsync(now, ct);
        var searches = (await savedSearches.GetAllAsync(ct))
            .Where(s => !suspendedIds.Contains(s.MemberId))
            .ToList();

        if (searches.Count == 0)
            return 0;

        var allListings = await listings.GetAllAsync(ct);
        var matched = await savedSearches.GetMatchedListingIdsAsync(searches.Select(s => s.Id).ToList(), ct);
        var newMatches = 0;
        var announced = new Dictionary<Guid, List<Listing>>();

        foreach (var memberSearches in searches.GroupBy(s => s.MemberId))
        {
            var memberId = memberSearches.Key;
            var blockedIds = await blocks.GetBlockedIdsAsync(memberId, ct);
            var candidates = SavedSearchMatcher.Candidates(allListings, memberId, suspendedIds, blockedIds);
            var found = new List<Listing>();

            foreach (var search in memberSearches)
            {
                var seen = matched.GetValueOrDefault(search.Id);
                foreach (var listing in SavedSearchMatcher.Find(search, candidates).Where(l => seen?.Contains(l.Id) != true))
                {
                    savedSearches.AddMatch(SavedSearchMatch.Create(search.Id, listing.Id, now));
                    newMatches++;
                    if (!found.Contains(listing))
                        found.Add(listing);
                }
            }

            foreach (var listing in found)
            {
                var notification = Notification.Create(
                    memberId, NotificationType.SavedSearchMatch,
                    $"New listing for your saved search: {listing.Title}", listing.Id, now);
                if (notification.IsSuccess)
                    notifications.Add(notification.Value);
            }

            if (found.Count > 0)
                announced[memberId] = found;
        }

        if (newMatches == 0)
            return 0;

        await unitOfWork.CommitAsync(ct);

        // Push only after the commit, like the chat messages; PushNotifier never throws for a failed push.
        foreach (var (memberId, found) in announced)
            await push.SendAsync(memberId, PushFor(found), ct);

        return announced.Values.Sum(found => found.Count);
    }

    // One push per member and run. The server does not know the member's language, so the text is in
    // Romanian (the app's default), like the push for a new message.
    private static PushPayload PushFor(List<Listing> found) =>
        found.Count == 1
            ? new PushPayload("Anunț nou pentru căutarea ta", found[0].Title, $"/listings/{found[0].Id}")
            : new PushPayload("Anunțuri noi pentru căutările tale", $"{found.Count} anunțuri noi se potrivesc căutărilor salvate.", "/notifications");
}
