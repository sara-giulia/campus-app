using CampusMarket.Api.Domain.Common;

namespace CampusMarket.Api.Features.Admin.ModelVersions;

internal static class ModelVersionErrors
{
    public static Error UnknownModel(string? model) =>
        Error.NotFound("ModelVersion.UnknownModel", $"There is no versioned model '{model}'. Use Category or Spam.");

    public static Error Unavailable(int version) =>
        Error.Validation("ModelVersion.Unavailable",
            $"v{version} is a built-in model that is no longer shipped with the API, so it cannot be activated.");

    public static Error NotFound(Guid versionId) =>
        Error.NotFound("ModelVersion.NotFound", $"Model version '{versionId}' was not found.");
}
