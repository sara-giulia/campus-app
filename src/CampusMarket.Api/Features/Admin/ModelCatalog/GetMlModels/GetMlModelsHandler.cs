using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.ML;
using CampusMarket.Api.Domain.Common;

namespace CampusMarket.Api.Features.Admin.ModelCatalog.GetMlModels;

// Pure query, no database: the catalog says which models are loaded and reads their metadata files.
// Never fails: a model that is not loaded or has no metadata is still listed.
public sealed class GetMlModelsHandler(IMlModelCatalog catalog) : IQueryHandler<GetMlModelsQuery, GetMlModelsResponse>
{
    public async Task<Result<GetMlModelsResponse>> HandleAsync(GetMlModelsQuery query, CancellationToken ct)
    {
        var models = await catalog.GetModelsAsync(ct);

        var items = models
            .Select(model => new MlModelItem(
                model.Key,
                model.File,
                model.Loaded,
                model.Retrainable,
                model.Algorithm,
                model.TrainedAt,
                model.Metrics.Select(metric => new MlModelMetricItem(metric.Name, metric.Value)).ToList()))
            .ToList();

        return new GetMlModelsResponse(items);
    }
}
