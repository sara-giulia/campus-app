using CampusMarket.Api.Infrastructure.ML;

namespace CampusMarket.IntegrationTests.Infrastructure;

// A [Fact] that needs the image part of CLIP in the test output (not in git). Without it the test is skipped with the command to run.
public sealed class PhotoModelFactAttribute : FactAttribute
{
    public PhotoModelFactAttribute()
    {
        var model = Path.Combine(AppContext.BaseDirectory, "ml-models", "photo-category", ClipPhotoCategorySuggester.ModelFile);
        if (!File.Exists(model))
            Skip = "The photo model is missing: run ml/scripts/download-photo-model.sh";
    }
}
