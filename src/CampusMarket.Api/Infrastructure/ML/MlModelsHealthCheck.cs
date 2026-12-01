using CampusMarket.Api.Domain.ModelVersions;
using CampusMarket.Api.Infrastructure.ML.Versions;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

namespace CampusMarket.Api.Infrastructure.ML;

// Ready only when every trained model can be used: the Category and Spam models have an active version
// loaded in ActiveModelRegistry (at startup, from the database), the other three are files next to the API.
public sealed class MlModelsHealthCheck(IOptions<MlOptions> options, ActiveModelRegistry registry) : IHealthCheck
{
    public static readonly string[] ModelFiles =
        ["price-regression.zip", "similar-listings.zip", "message-spam.zip"];

    public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        var folder = Path.Combine(AppContext.BaseDirectory, options.Value.ModelsPath);
        var missingFiles = ModelFiles.Where(file => !File.Exists(Path.Combine(folder, file))).ToList();
        var notLoaded = Enum.GetValues<MlModel>().Where(model => registry.Get(model) is null).ToList();

        if (missingFiles.Count == 0 && notLoaded.Count == 0)
        {
            var versions = Enum.GetValues<MlModel>().Select(model => $"{model} v{registry.Get(model)!.Version}");
            return Task.FromResult(HealthCheckResult.Healthy("All ML models are ready (" + string.Join(", ", versions) + ")."));
        }

        var problems = new List<string>();
        if (missingFiles.Count > 0)
            problems.Add("Missing ML models: " + string.Join(", ", missingFiles));
        if (notLoaded.Count > 0)
            problems.Add("No active version loaded: " + string.Join(", ", notLoaded));

        return Task.FromResult(HealthCheckResult.Unhealthy(string.Join(". ", problems)));
    }
}
