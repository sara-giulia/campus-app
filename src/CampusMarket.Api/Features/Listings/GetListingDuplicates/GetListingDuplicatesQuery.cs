using CampusMarket.Api.Common.CQRS;

namespace CampusMarket.Api.Features.Listings.GetListingDuplicates;

public sealed record GetListingDuplicatesQuery(Guid Id, Guid RequesterId) : IQuery<GetListingDuplicatesResponse>
{
    // How many almost identical listings are returned at most.
    public const int MaxResults = 3;
}
