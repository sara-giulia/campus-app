using CampusMarket.Api.Common.Categories;
using CampusMarket.Api.Common.Search;
using CampusMarket.Api.Infrastructure.Observability;
using Microsoft.Extensions.Options;
using Microsoft.ML.OnnxRuntime;
using SessionOptions = Microsoft.ML.OnnxRuntime.SessionOptions;

namespace CampusMarket.Api.Infrastructure.ML;

// The text part of CLIP ViT-B/32 (OpenAI, MIT license) run locally with ONNX Runtime: a short text becomes a
// 512-d vector in the same space as the image embeddings, so a photo's vector can be compared with a title's.
// Loaded only when text_model.onnx + vocab.json + merges.txt are next to the API (ml/scripts/download-photo-model.sh
// --with-text); without them AddCampusMarketSearch does not register IClipTextEmbedder and the title lane of the
// search by photo is simply off. Runs on one thread like the image side; memory is what Render lacks.
public sealed class ClipTextEmbedder : IClipTextEmbedder, IDisposable
{
    public const string ModelFile = "text_model.onnx";
    public const string ModelName = "clip-vit-base-patch32-text@6b7c523";
    private const string MetricModel = "title-embedding";

    // CLIP text encoder's fixed context length; the tokenizer truncates longer titles.
    private const int MaxTokens = 77;

    private static readonly string[] InputNames = ["input_ids"];
    private static readonly string[] OutputNames = ["text_embeds"];

    private readonly ClipTokenizer _tokenizer;
    private readonly InferenceSession _session;
    private readonly RunOptions _runOptions = new();
    private readonly MetricsRegistry _metrics;
    // One text at a time: on Render there is a tenth of a CPU, two at once only use more memory.
    private readonly Lock _gate = new();

    public ClipTextEmbedder(IOptions<PhotoCategoryOptions> options, MetricsRegistry metrics)
    {
        _metrics = metrics;
        _tokenizer = ClipTokenizer.Load(options.Value.FullModelPath);

        using var sessionOptions = new SessionOptions
        {
            IntraOpNumThreads = options.Value.Threads,
            InterOpNumThreads = 1,
            GraphOptimizationLevel = GraphOptimizationLevel.ORT_ENABLE_ALL
        };
        sessionOptions.AddSessionConfigEntry("session.disable_prepacking", "1");
        _session = new InferenceSession(Path.Combine(options.Value.FullModelPath, ModelFile), sessionOptions);
    }

    public static bool FilesExist(PhotoCategoryOptions options) =>
        File.Exists(Path.Combine(options.FullModelPath, ModelFile)) && ClipTokenizer.FilesExist(options.FullModelPath);

    string IClipTextEmbedder.ModelName => ModelName;

    public float[] Embed(string text) =>
        _metrics.MeasurePrediction(MetricModel, () => EmbedTokens(_tokenizer.TokenIds(text)));

    // Separate entry for the ids so unit tests can check the tokenizer and the model side by side.
    internal float[] EmbedTokens(long[] ids)
    {
        if (ids.Length > MaxTokens)
            ids = [.. ids.Take(MaxTokens - 1), ClipTokenizer.EndOfText];
        long[] shape = [1, ids.Length];

        float[] vector;
        lock (_gate)
        {
            using var input = OrtValue.CreateTensorValueFromMemory(ids, shape);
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
