using CampusMarket.Api.Common.CQRS;

namespace CampusMarket.Api.Features.Admin.ModelCatalog.GetMlModels;

// Every ML model of the API, read-only (GET /api/v1/admin/ml/models). No parameters.
public sealed record GetMlModelsQuery : IQuery<GetMlModelsResponse>;
