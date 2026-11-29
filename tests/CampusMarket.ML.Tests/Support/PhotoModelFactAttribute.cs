extern alias api;

using api::CampusMarket.Api.Infrastructure.ML;

namespace CampusMarket.ML.Tests.Support;

// A [Fact] that needs the image part of CLIP (ml/models/photo-category, not in git). Without the file the test is
// skipped with the command to run; the CI downloads the model first, so there it always runs.
public sealed class PhotoModelFactAttribute : FactAttribute
{
    public static string ModelFolder { get; } = Path.Combine(TestPaths.MlDirectory, "models", "photo-category");

    public static bool ModelExists => File.Exists(Path.Combine(ModelFolder, ClipPhotoCategorySuggester.ModelFile));

    public PhotoModelFactAttribute()
    {
        if (!ModelExists)
            Skip = "The photo model is missing: run ml/scripts/download-photo-model.sh";
    }
}

// A [Fact] that also needs the text part of CLIP and its tokenizer (download-photo-model.sh --with-text): only the
// checks of the committed prompt vectors.
public sealed class PhotoTextModelFactAttribute : FactAttribute
{
    private static readonly string[] Files = ["text_model.onnx", "vocab.json", "merges.txt"];

    public PhotoTextModelFactAttribute()
    {
        if (!Files.All(file => File.Exists(Path.Combine(PhotoModelFactAttribute.ModelFolder, file))))
            Skip = "The text part of the photo model is missing: run ml/scripts/download-photo-model.sh --with-text";
    }
}
