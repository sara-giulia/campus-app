using CampusMarket.Api.Common.CQRS;

namespace CampusMarket.Api.Features.Admin.Retraining.GetRetrainingRuns;

// Admins only (the endpoint needs the "Admin" policy). Same paging rules as the audit log.
public sealed record GetRetrainingRunsQuery(
    int Page = GetRetrainingRunsQuery.DefaultPage,
    int PageSize = GetRetrainingRunsQuery.DefaultPageSize) : IQuery<GetRetrainingRunsResponse>
{
    public const int DefaultPage = 1;
    public const int DefaultPageSize = 20;
    public const int MaxPageSize = 100;
}

public sealed record GetRetrainingRunsResponse(
    IReadOnlyList<RetrainingRunItem> Items, int TotalCount, int Page, int PageSize, int TotalPages);
