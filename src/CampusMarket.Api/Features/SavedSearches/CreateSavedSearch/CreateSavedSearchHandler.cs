using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Domain.Blocks;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Domain.SavedSearches;

namespace CampusMarket.Api.Features.SavedSearches.CreateSavedSearch;

// Saves the search and records the listings it already finds, so the background job announces only
// the listings that appear after this moment.
public sealed class CreateSavedSearchHandler(
    ISavedSearchRepository savedSearches,
    IListingRepository listings,
    IMemberRepository members,
    IMemberBlockRepository blocks,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
    : ICommandHandler<CreateSavedSearchCommand, SavedSearchResponse>
{
    public async Task<Result<SavedSearchResponse>> HandleAsync(
        CreateSavedSearchCommand command, CancellationToken ct)
    {
        var now = timeProvider.GetUtcNow();

        var created = SavedSearch.Create(new SavedSearch.NewSavedSearch(
            command.MemberId, command.Keyword, command.Category, command.Condition,
            command.MinPrice, command.MaxPrice, now));
        if (created.IsFailure)
            return Result<SavedSearchResponse>.Failure(created.Error);

        var member = await members.GetByIdAsync(command.MemberId, ct);
        if (member is null)
            return Result<SavedSearchResponse>.Failure(
                Error.NotFound("Member.NotFound", $"Member '{command.MemberId}' was not found."));

        var search = created.Value;
        var existing = await savedSearches.GetByMemberAsync(command.MemberId, ct);

        if (existing.Any(s => s.HasSameCriteria(search)))
            return Result<SavedSearchResponse>.Failure(
                Error.Conflict("SavedSearch.AlreadyExists", "You already saved a search with these criteria."));

        if (existing.Count >= SavedSearch.MaxPerMember)
            return Result<SavedSearchResponse>.Failure(
                Error.Validation("SavedSearch.LimitReached",
                    $"You can keep at most {SavedSearch.MaxPerMember} saved searches. Delete one first."));

        savedSearches.Add(search);

        var suspendedIds = await members.GetSuspendedIdsAsync(now, ct);
        var blockedIds = await blocks.GetBlockedIdsAsync(command.MemberId, ct);
        var candidates = SavedSearchMatcher.Candidates(await listings.GetAllAsync(ct), command.MemberId, suspendedIds, blockedIds);
        foreach (var listing in SavedSearchMatcher.Find(search, candidates))
            savedSearches.AddMatch(SavedSearchMatch.Create(search.Id, listing.Id, now));

        await unitOfWork.CommitAsync(ct);

        return SavedSearchResponse.From(search);
    }
}
