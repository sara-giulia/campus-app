namespace CampusMarket.Api.Common.Categories;

// Section "Ml:PhotoCategory". Enabled: load CLIP when its file is there (off in the integration tests, which use a
// fake). ModelPath: relative to the API folder. Threads: ONNX Runtime threads for one photo (1 on Render).
// MinConfidence: below it no category is returned; chosen on the dev photos of ml/data/photos.csv
// (docs/ml/photo-category.md), the same rule as the text suggestion.
public sealed class PhotoCategoryOptions
{
    public const string SectionName = "Ml:PhotoCategory";

    public bool Enabled { get; set; } = true;
    public string ModelPath { get; set; } = Path.Combine("ml-models", "photo-category");
    public int Threads { get; set; } = 1;
    public double MinConfidence { get; set; } = 0.6;

    public string FullModelPath => Path.Combine(AppContext.BaseDirectory, ModelPath);
}
