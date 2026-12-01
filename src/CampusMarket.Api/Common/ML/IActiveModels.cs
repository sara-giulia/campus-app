using CampusMarket.Api.Domain.ModelVersions;

namespace CampusMarket.Api.Common.ML;

// The model versions the API predicts with right now (Category and Spam), and their decision thresholds.
// The implementation (Infrastructure/ML/ActiveModelRegistry) holds the loaded ML.NET models; the handlers
// only see this interface, so Features never depend on Microsoft.ML.
public interface IActiveModels
{
    /// <summary>
    /// The id of the version loaded for <paramref name="model"/>; null before it is loaded at startup.
    /// </summary>
    Guid? ActiveVersionId(MlModel model);

    /// <summary>
    /// The minimum confidence for showing a category suggestion: the active Category version's setting,
    /// or Ml:Category:MinConfidence when the version has none (BuiltIn).
    /// </summary>
    double CategoryMinConfidence { get; }

    /// <summary>
    /// The spam probability threshold: the active Spam version's setting, or Ml:Spam:Threshold when the
    /// version has none (BuiltIn).
    /// </summary>
    double SpamThreshold { get; }

    /// <summary>
    /// False for a BuiltIn version whose model file is no longer shipped with the API (the file in ml-models has
    /// another SHA-256, or is missing): it cannot be loaded, so it cannot be activated. True for every other version.
    /// </summary>
    bool IsAvailable(ModelVersion version);

    /// <summary>
    /// Loads the model of <paramref name="version"/> (its artifact, or the shipped file for a BuiltIn version),
    /// checks that it predicts, and makes it the one the API uses. Predictions already running finish on the
    /// previous model. Throws when the model cannot be loaded; the previous model then stays in use.
    /// </summary>
    Task LoadAsync(ModelVersion version, CancellationToken ct);
}
