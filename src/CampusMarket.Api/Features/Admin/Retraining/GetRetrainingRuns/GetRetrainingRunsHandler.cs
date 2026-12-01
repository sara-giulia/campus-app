using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.ModelVersions;

namespace CampusMarket.Api.Features.Admin.Retraining.GetRetrainingRuns;

// Pure query: one page of the retraining runs, newest first, paged in the database. No IUnitOfWork
// (a run left Queued too long is failed by RetrainingRunWatchdog, not here).
public sealed class GetRetrainingRunsHandler(IRetrainingRunRepository runs)
    : IQueryHandler<GetRetrainingRunsQuery, GetRetrainingRunsResponse>
{
    public async Task<Result<GetRetrainingRunsResponse>> HandleAsync(GetRetrainingRunsQuery query, CancellationToken ct)
    {
        if (query.Page < 1)
            return Result<GetRetrainingRunsResponse>.Failure(RetrainingErrors.InvalidPage());
        if (query.PageSize < 1 || query.PageSize > GetRetrainingRunsQuery.MaxPageSize)
            return Result<GetRetrainingRunsResponse>.Failure(
                RetrainingErrors.InvalidPageSize(GetRetrainingRunsQuery.MaxPageSize));

        var (items, total) = await runs.GetPageAsync(query.Page, query.PageSize, ct);
        var totalPages = (total + query.PageSize - 1) / query.PageSize;

        return new GetRetrainingRunsResponse(
            items.Select(r => RetrainingRunItem.From(r)).ToList(), total, query.Page, query.PageSize, totalPages);
    }
}
