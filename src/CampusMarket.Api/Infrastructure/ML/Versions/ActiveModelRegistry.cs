using System.Collections.Concurrent;
using CampusMarket.Api.Common.Categories;
using CampusMarket.Api.Common.ML;
using CampusMarket.Api.Common.Moderation;
using CampusMarket.Api.Domain.ModelVersions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Primitives;
using Microsoft.ML;
using ListingCategory = CampusMarket.Api.Domain.Listings.Category;

namespace CampusMarket.Api.Infrastructure.ML.Versions;

// The loaded model and settings of a version. Immutable: a new version replaces the whole record.
public sealed record ActiveModel(Guid VersionId, int Version, ITransformer Transformer, ModelSettings Settings);

// Singleton that holds the active Category and Spam models. VersionedModelLoader hands them to the
// PredictionEnginePools; when a version is activated the record is swapped and the reload token fires,
// so the pools build new prediction engines while predictions already running finish on the old ones.
// Only one API instance is assumed (Render free); several instances would each need to be told.
public sealed partial class ActiveModelRegistry(
    IServiceScopeFactory scopeFactory,
    IOptions<MlOptions> mlOptions,
    IOptions<CategorySuggestionOptions> categoryOptions,
    IOptions<SpamDetectionOptions> spamOptions,
    ILogger<ActiveModelRegistry> logger)
    : IActiveModels
{
    // The loaded and checked model of each shipped file, by model and SHA-256, shared by every host of the process.
    // The API has one host, so this changes nothing there; the integration tests start a host per test and would
    // otherwise load and check the same files again in each one. Only BuiltIn versions: a shipped file never
    // changes under a SHA, and the retrained (Accepted) versions are loaded from the database every time.
    // A failed load is not added, so it fails again on the next load.
    private static readonly ConcurrentDictionary<(MlModel Model, string Sha256), ITransformer> BuiltInTransformers = new();

    private readonly Lock _swapLock = new();
    private readonly Dictionary<MlModel, Slot> _slots = Enum.GetValues<MlModel>().ToDictionary(m => m, _ => new Slot());

    // The SHA-256 of each shipped file, read once: the ml-models folder does not change while the API runs.
    // Null when the file is missing.
    private readonly Dictionary<MlModel, Lazy<string?>> _shippedSha = Enum.GetValues<MlModel>().ToDictionary(
        m => m, m => new Lazy<string?>(() => ShippedSha256(mlOptions.Value, m), LazyThreadSafetyMode.ExecutionAndPublication));

    public Guid? ActiveVersionId(MlModel model) => Get(model)?.VersionId;

    public double CategoryMinConfidence =>
        Get(MlModel.Category)?.Settings.MinConfidence ?? categoryOptions.Value.MinConfidence;

    public double SpamThreshold =>
        Get(MlModel.Spam)?.Settings.Threshold ?? spamOptions.Value.Threshold;

    public bool IsAvailable(ModelVersion version) =>
        version.Status != ModelVersionStatus.BuiltIn
        || string.Equals(_shippedSha[version.Model].Value, version.ModelSha256, StringComparison.Ordinal);

    public ActiveModel? Get(MlModel model) => Volatile.Read(ref _slots[model].Active);

    /// <summary>
    /// The model the pool must use; throws while nothing is loaded yet (the startup load runs before the
    /// API accepts requests, so this only happens when that load failed: /health/ready is then unhealthy).
    /// </summary>
    public ITransformer GetTransformer(MlModel model) =>
        Get(model)?.Transformer
        ?? throw new InvalidOperationException($"No version of the {model} model is loaded.");

    public IChangeToken GetReloadToken(MlModel model) =>
        new CancellationChangeToken(Volatile.Read(ref _slots[model].Reload).Token);

    public async Task LoadAsync(ModelVersion version, CancellationToken ct)
    {
        // ReadModelAsync checks the SHA-256 of the bytes on every load, cached or not.
        var bytes = await ReadModelAsync(version, ct);
        var transformer = version.Status == ModelVersionStatus.BuiltIn
            ? BuiltInTransformers.GetOrAdd(
                (version.Model, version.ModelSha256),
                static (key, modelBytes) => LoadAndCheck(key.Model, modelBytes),
                bytes)
            : LoadAndCheck(version.Model, bytes);
        Set(version.Model, new ActiveModel(version.Id, version.Version, transformer, version.Settings));
        LogLoaded(logger, version.Model, version.Version, version.Id);
    }

    /// <summary>
    /// Makes <paramref name="active"/> the model in use and tells the pool to rebuild its engines.
    /// </summary>
    public void Set(MlModel model, ActiveModel active)
    {
        CancellationTokenSource previous;
        lock (_swapLock)
        {
            var slot = _slots[model];
            // The new model first, then the token: the pool's reload callback calls GetModel and must see it.
            Volatile.Write(ref slot.Active, active);
            previous = Interlocked.Exchange(ref slot.Reload, new CancellationTokenSource());
        }

        // Not disposed: a reader may still be asking it for its token; it holds no timer or wait handle.
        previous.Cancel();
    }

    private async Task<byte[]> ReadModelAsync(ModelVersion version, CancellationToken ct)
    {
        switch (version.Status)
        {
            case ModelVersionStatus.BuiltIn:
            {
                // A BuiltIn version is the shipped file with that SHA; after a deploy with another file the old
                // BuiltIn version can no longer be loaded (its bytes are gone).
                var path = ShippedModels.PathOf(mlOptions.Value, version.Model);
                if (!File.Exists(path))
                    throw new InvalidOperationException($"The shipped model file {ShippedModels.FileName(version.Model)} is missing.");
                var bytes = await File.ReadAllBytesAsync(path, ct);
                if (!string.Equals(ModelArtifact.Sha256Of(bytes), version.ModelSha256, StringComparison.Ordinal))
                    throw new InvalidOperationException(
                        $"The shipped model file of {version.Model} is not the one of v{version.Version} any more (SHA-256 differs).");
                return bytes;
            }
            case ModelVersionStatus.Accepted:
            {
                using var scope = scopeFactory.CreateScope();
                var artifacts = scope.ServiceProvider.GetRequiredService<IModelArtifactRepository>();
                var bytes = await artifacts.GetContentAsync(version.Id, ct)
                            ?? throw new InvalidOperationException($"v{version.Version} of {version.Model} has no stored model.");
                if (!string.Equals(ModelArtifact.Sha256Of(bytes), version.ModelSha256, StringComparison.Ordinal))
                    throw new InvalidOperationException(
                        $"The stored model of v{version.Version} of {version.Model} does not match its SHA-256.");
                return bytes;
            }
            default:
                throw new InvalidOperationException("A rejected version has no model to load.");
        }
    }

    private static string? ShippedSha256(MlOptions options, MlModel model)
    {
        var path = ShippedModels.PathOf(options, model);
        return File.Exists(path) ? ModelArtifact.Sha256Of(File.ReadAllBytes(path)) : null;
    }

    // Loads the .zip and makes one prediction with it, so a model with the wrong columns or labels is refused
    // here instead of failing the first request after the swap.
    private static ITransformer LoadAndCheck(MlModel model, byte[] bytes)
    {
        var mlContext = new MLContext();
        using var stream = new MemoryStream(bytes, writable: false);
        var transformer = mlContext.Model.Load(stream, out _);

        switch (model)
        {
            case MlModel.Category:
            {
                using var engine = mlContext.Model.CreatePredictionEngine<CategoryInput, CategoryPrediction>(transformer);
                var prediction = engine.Predict(new CategoryInput { Title = "Culegere de probleme de matematică", Description = string.Empty });
                if (!Enum.TryParse<ListingCategory>(prediction.PredictedLabel, out _) || prediction.Score.Length == 0)
                    throw new InvalidOperationException("The category model does not predict a known category.");
                break;
            }
            case MlModel.Spam:
            {
                using var engine = mlContext.Model.CreatePredictionEngine<SpamInput, SpamPrediction>(transformer);
                var prediction = engine.Predict(new SpamInput { Title = "Calculator științific", Description = string.Empty, Price = 50 });
                if (float.IsNaN(prediction.Probability) || prediction.Probability is < 0 or > 1)
                    throw new InvalidOperationException("The spam model does not predict a probability.");
                break;
            }
            default:
                throw new ArgumentOutOfRangeException(nameof(model), model, "Unknown model.");
        }

        return transformer;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Loaded v{Version} of the {Model} model ({VersionId}).")]
    private static partial void LogLoaded(ILogger logger, MlModel model, int version, Guid versionId);

    // Fields, not properties, so Volatile/Interlocked can work on them.
    private sealed class Slot
    {
        public ActiveModel? Active;
        public CancellationTokenSource Reload = new();
    }
}
