using CampusMarket.Api.Common.Categories;
using CampusMarket.Api.Common.Search;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Infrastructure.Observability;
using Microsoft.Extensions.Options;
using Microsoft.ML.OnnxRuntime;
using SessionOptions = Microsoft.ML.OnnxRuntime.SessionOptions;

namespace CampusMarket.Api.Infrastructure.ML;

// The category from a photo with CLIP ViT-B/32 (OpenAI, MIT license), zero-shot: the photo becomes a vector with
// the image part of the model (ONNX, 8-bit weights, Xenova/clip-vit-base-patch32, ~89 MB, ~100 MB of memory),
// which is compared with the vectors of the category texts (PhotoCategoryPrompts). Nothing is trained on our
// photos. Why this model and how it was measured: docs/ml/photo-category.md.
// The same CLIP vector is reused for search by photo (IImageEmbedder): the DB keeps one vector per photo
// and the search ranks by cosine distance, so the two features share the only ONNX session.
public sealed class ClipPhotoCategorySuggester : IPhotoCategorySuggester, IImageEmbedder, IDisposable
{
    public const string ModelFile = "vision_model_int8.onnx";
    public const string ModelName = "clip-vit-base-patch32-int8@6b7c523";
    private const string MetricModel = "photo-category";

    private static readonly string[] InputNames = ["pixel_values"];
    private static readonly string[] OutputNames = ["image_embeds"];

    private readonly InferenceSession _session;
    private readonly RunOptions _runOptions = new();
    private readonly PhotoCategoryPrompts _prompts;
    private readonly MetricsRegistry _metrics;
    // One photo at a time: on Render there is a tenth of a CPU, two at once only use more memory.
    private readonly Lock _gate = new();

    public ClipPhotoCategorySuggester(IOptions<PhotoCategoryOptions> options, IOptions<MlOptions> mlOptions, MetricsRegistry metrics)
    {
        _metrics = metrics;
        _prompts = PhotoCategoryPrompts.Load(PromptsPath(mlOptions.Value));
        if (_prompts.Model != ModelName)
            throw new InvalidOperationException(
                $"{PhotoCategoryPrompts.FileName} was made with {_prompts.Model}, not {ModelName}: run the --photo-prompts training again.");

        using var sessionOptions = new SessionOptions
        {
            IntraOpNumThreads = options.Value.Threads,
            InterOpNumThreads = 1,
            GraphOptimizationLevel = GraphOptimizationLevel.ORT_ENABLE_ALL
        };
        // Without this ONNX Runtime keeps a second, repacked copy of the 8-bit weights: ~150 MB instead of ~100 MB
        // on Linux, for ~5 ms less per photo (measured, docs/ml/photo-category.md). Memory is what Render lacks.
        sessionOptions.AddSessionConfigEntry("session.disable_prepacking", "1");
        _session = new InferenceSession(Path.Combine(options.Value.FullModelPath, ModelFile), sessionOptions);
    }

    public static string PromptsPath(MlOptions options) =>
        Path.Combine(AppContext.BaseDirectory, options.ModelsPath, PhotoCategoryPrompts.FileName);

    public static bool FilesExist(PhotoCategoryOptions options, MlOptions mlOptions) =>
        File.Exists(Path.Combine(options.FullModelPath, ModelFile)) && File.Exists(PromptsPath(mlOptions));

    public Result<CategorySuggestion> Suggest(byte[] image)
    {
        var pixels = ClipImage.ToPixels(image);
        if (pixels.IsFailure)
            return Result<CategorySuggestion>.Failure(pixels.Error);

        var scores = _metrics.MeasurePrediction(MetricModel, () => _prompts.Score(Embed(pixels.Value)));
        var best = scores.MaxBy(s => s.Value);
        return new CategorySuggestion(best.Key, Math.Round(best.Value, 2, MidpointRounding.AwayFromZero));
    }

    // IImageEmbedder: pre-processed bytes → length-1 CLIP vector. Same session as Suggest; used by the
    // search by photo to compare an uploaded image with the stored vectors of the photos.
    string IImageEmbedder.ModelName => ModelName;

    Result<float[]> IImageEmbedder.Embed(byte[] image)
    {
        var pixels = ClipImage.ToPixels(image);
        if (pixels.IsFailure)
            return Result<float[]>.Failure(pixels.Error);

        return _metrics.MeasurePrediction(MetricModel, () => Embed(pixels.Value));
    }

    // The image_embeds output, made length 1 so the comparison with the texts is a dot product.
    public float[] Embed(float[] pixels)
    {
        long[] shape = [1, 3, ClipImage.Size, ClipImage.Size];
        float[] vector;
        lock (_gate)
        {
            using var input = OrtValue.CreateTensorValueFromMemory(pixels, shape);
            using var outputs = _session.Run(_runOptions, InputNames, [input], OutputNames);
            vector = outputs[0].GetTensorDataAsSpan<float>().ToArray();
        }

        var norm = MathF.Sqrt(vector.Sum(v => v * v));
        for (var i = 0; i < vector.Length; i++)
            vector[i] /= norm;
        return vector;
    }

    public void Dispose()
    {
        _session.Dispose();
        _runOptions.Dispose();
    }
}
