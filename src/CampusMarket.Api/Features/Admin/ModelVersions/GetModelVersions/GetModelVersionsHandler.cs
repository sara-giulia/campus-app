using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.ML;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.ModelVersions;

namespace CampusMarket.Api.Features.Admin.ModelVersions.GetModelVersions;

// Pure query: the version history of one model (metrics, gate reasons, which one is active). No IUnitOfWork.
public sealed class GetModelVersionsHandler(IModelVersionRepository versions, IActiveModels activeModels)
    : IQueryHandler<GetModelVersionsQuery, GetModelVersionsResponse>
{
    public async Task<Result<GetModelVersionsResponse>> HandleAsync(GetModelVersionsQuery query, CancellationToken ct)
    {
        if (MlModels.Parse(query.Model) is not { } model)
            return Result<GetModelVersionsResponse>.Failure(ModelVersionErrors.UnknownModel(query.Model));

        var all = await versions.GetByModelAsync(model, ct);
        var items = all
            .OrderByDescending(v => v.Version)
            .Select(v => ModelVersionItem.From(v, activeModels.IsAvailable(v)))
            .ToList();
        var active = all.FirstOrDefault(v => v.IsActive)?.Id;

        return new GetModelVersionsResponse(model, active, activeModels.ActiveVersionId(model), items);
    }
}
