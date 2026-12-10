using Microsoft.ML.OnnxRuntime;
using SessionOptions = Microsoft.ML.OnnxRuntime.SessionOptions;

namespace CampusMarket.Api.Infrastructure.ML;

// Shared setup for the CLIP ONNX sessions (image and text). Both run one input at a time on Render, where
// memory is scarce (a tenth of a CPU, ~100 MB of RAM), and both L2-normalize their output so the two vectors
// can be compared with a dot product. Keeping this in one place avoids the two session configurations drifting.
internal static class OnnxInference
{
    // IntraOpNumThreads = options.Threads; InterOpNumThreads = 1; ORT_ENABLE_ALL; disable_prepacking.
    // Prepacking keeps a second, repacked copy of the weights (8-bit or float) in memory for a small speedup
    // measured in a few ms per inference (see docs/ml/photo-category.md). We trade that for the memory.
    public static InferenceSession CreateSingleThreadedSession(string modelPath, int threads)
    {
        using var sessionOptions = new SessionOptions
        {
            IntraOpNumThreads = threads,
            InterOpNumThreads = 1,
            GraphOptimizationLevel = GraphOptimizationLevel.ORT_ENABLE_ALL
        };
        sessionOptions.AddSessionConfigEntry("session.disable_prepacking", "1");
        return new InferenceSession(modelPath, sessionOptions);
    }

    // Scales the vector to length 1 so the comparison with another CLIP vector is a dot product.
    public static void NormalizeInPlace(float[] vector)
    {
        var norm = MathF.Sqrt(vector.Sum(v => v * v));
        for (var i = 0; i < vector.Length; i++)
            vector[i] /= norm;
    }
}
