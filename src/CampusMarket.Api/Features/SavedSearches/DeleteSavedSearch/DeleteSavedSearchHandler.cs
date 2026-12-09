using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.SavedSearches;

namespace CampusMarket.Api.Features.SavedSearches.DeleteSavedSearch;

public sealed class DeleteSavedSearchHandler(
    ISavedSearchRepository savedSearches,
    IUnitOfWork unitOfWork)
    : ICommandHandler<DeleteSavedSearchCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(
        DeleteSavedSearchCommand command, CancellationToken ct)
    {
        // Only the member's own search is looked up, so nobody can delete someone else's
        // (a search of another member answers 404, like one that does not exist).
        var search = await savedSearches.GetForMemberAsync(command.MemberId, command.SavedSearchId, ct);

        if (search is null)
            return Result<Guid>.Failure(
                Error.NotFound("SavedSearch.NotFound", $"Saved search '{command.SavedSearchId}' was not found."));

        savedSearches.Delete(search);
        await unitOfWork.CommitAsync(ct);

        return search.Id;
    }
}
