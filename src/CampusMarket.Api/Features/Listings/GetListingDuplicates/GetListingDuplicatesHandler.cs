using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Search;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Listings;
using Microsoft.Extensions.Options;

namespace CampusMarket.Api.Features.Listings.GetListingDuplicates;

// Pure query, asked by the frontend before it publishes a draft: the seller's other listings whose title
// and description are almost identical in meaning (cosine >= Ml:Duplicates:Threshold). Only a warning:
// publishing does not look at it. Candidates: the seller's Active, Reserved and Expired listings (an
// expired one is better renewed than posted again); other drafts, Sold and Hidden listings are not.
// Equal similarities: the newest first, then by id, so the answer does not change between calls.
public sealed class GetListingDuplicatesHandler(
    IListingRepository repository, IDuplicateListingFinder finder, IOptions<DuplicateListingOptions> options)
    : IQueryHandler<GetListingDuplicatesQuery, GetListingDuplicatesResponse>
{
    private static readonly ListingStatus[] CandidateStatuses =
        [ListingStatus.Active, ListingStatus.Reserved, ListingStatus.Expired];

    public async Task<Result<GetListingDuplicatesResponse>> HandleAsync(
        GetListingDuplicatesQuery query, CancellationToken ct)
    {
        var draft = await repository.GetByIdAsync(query.Id, ct);

        if (draft is null)
            return Result<GetListingDuplicatesResponse>.Failure(
                Error.NotFound("Listing.NotFound", $"Listing '{query.Id}' was not found."));

        if (draft.SellerId != query.RequesterId)
            return Result<GetListingDuplicatesResponse>.Failure(
                Error.Forbidden("Listing.NotOwner", "Only the seller can check this listing for duplicates."));

        if (draft.Status != ListingStatus.Draft)
            return Result<GetListingDuplicatesResponse>.Failure(
                Error.Validation("Listing.NotDraft", "Only a draft listing can be checked for duplicates."));

        // Newest first: when there are too many vectors to compute, the recent listings are compared.
        var candidates = (await repository.GetAllAsync(ct))
            .Where(l => l.SellerId == draft.SellerId && l.Id != draft.Id && CandidateStatuses.Contains(l.Status))
            .OrderByDescending(l => l.CreatedAt)
            .ThenBy(l => l.Id)
            .ToList();

        var check = await finder.FindAsync(
            new DuplicateText(draft.Title, draft.Description),
            candidates.Select(l => new DuplicateCandidate(l.Id, l.Title, l.Description)).ToList(),
            ct);

        if (!check.Checked)
            return new GetListingDuplicatesResponse(false, []);

        var threshold = options.Value.Threshold;
        var byId = candidates.ToDictionary(l => l.Id);
        var items = check.Matches
            .Where(m => m.Similarity >= threshold && byId.ContainsKey(m.ListingId))
            .Select(m => (Listing: byId[m.ListingId], m.Similarity))
            .OrderByDescending(x => x.Similarity)
            .ThenByDescending(x => x.Listing.CreatedAt)
            .ThenBy(x => x.Listing.Id)
            .Take(GetListingDuplicatesQuery.MaxResults)
            .Select(x => new DuplicateListingItem(
                x.Listing.Id,
                x.Listing.Title,
                x.Listing.Status,
                // The seller's Active, Reserved or Expired listings: published, so priced.
                x.Listing.Price!.Amount,
                x.Listing.CreatedAt,
                x.Listing.ExpiresAt,
                Math.Round(x.Similarity, 2, MidpointRounding.AwayFromZero)))
            .ToList();

        return new GetListingDuplicatesResponse(true, items);
    }
}
