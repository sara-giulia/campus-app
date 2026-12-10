extern alias api;

using System.Globalization;
using System.Text.Json;
using api::CampusMarket.Api.Common.Categories;
using api::CampusMarket.Api.Common.Search;
using api::CampusMarket.Api.Domain.Listings;
using api::CampusMarket.Api.Infrastructure.ML;
using api::CampusMarket.Api.Infrastructure.Observability;
using CampusMarket.ML.Pipelines;
using CampusMarket.ML.Tests.Support;
using CampusMarket.ML.Training;
using Microsoft.Extensions.Options;
using Microsoft.ML.OnnxRuntime;
using SkiaSharp;
using Xunit.Abstractions;
using static CampusMarket.ML.Pipelines.ClassificationReport;

namespace CampusMarket.ML.Tests;

// The category from a photo with the real model (CLIP ViT-B/32 int8, ml/models/photo-category) on ml/data/photos:
// 116 photos from Wikimedia Commons with a free license (author and license in photos.csv), never used to build
// anything except the minimum confidence, which is chosen on the dev part only. Split by item ("laptop computer",
// "lab coat"...), so the test part only has objects the dev part does not. The baseline always answers the most
// frequent category. The numbers are in docs/ml/photo-category.md; the bars below are a bit under them.
public sealed class PhotoCategoryEvaluationTests(PhotoCategoryEvaluationTests.Photos photos, ITestOutputHelper output)
    : IClassFixture<PhotoCategoryEvaluationTests.Photos>
{
    [PhotoModelFact]
    public void On_the_test_photos_the_model_is_far_above_the_most_frequent_category()
    {
        var test = photos.Predictions("test");
        var accuracy = Accuracy(test);
        var baseline = MostFrequentShare(test);
        output.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"test: {test.Count} photos, accuracy {accuracy:F3}, most frequent category {baseline:F3}"));
        output.WriteLine(ToMarkdown(Multiclass(test, Enum.GetNames<Category>())));

        accuracy.Should().BeGreaterThanOrEqualTo(0.85);
        accuracy.Should().BeGreaterThanOrEqualTo(baseline + 0.5);
    }

    [PhotoModelFact]
    public void On_the_dev_photos_the_model_is_far_above_the_most_frequent_category()
    {
        var dev = photos.Predictions("dev");
        var accuracy = Accuracy(dev);
        output.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"dev: {dev.Count} photos, accuracy {accuracy:F3}, most frequent category {MostFrequentShare(dev):F3}"));
        foreach (var wrong in photos.Rows.Where(r => r.Prediction.Predicted != r.Prediction.Actual))
            output.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"  {wrong.Split,-4} {wrong.File}: {wrong.Prediction.Actual} -> {wrong.Prediction.Predicted} ({wrong.Prediction.Confidence:F2})"));

        accuracy.Should().BeGreaterThanOrEqualTo(0.8);
    }

    [PhotoModelFact]
    public void The_minimum_confidence_in_appsettings_is_the_one_chosen_on_the_dev_photos()
    {
        var table = ThresholdSelection.ConfidenceTable(photos.Predictions("dev"), ThresholdSelection.CategoryCandidates);
        var chosen = ThresholdSelection.ChooseMinConfidence(table);
        foreach (var row in table)
            output.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"{row.Threshold:F2}: shown {row.Coverage:F2}, right {row.Accuracy:F3}"));

        var test = ThresholdSelection.ConfidenceTable(photos.Predictions("test"), [chosen]).Single();
        output.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"chosen {chosen:F2}; on test: shown {test.Coverage:F2}, right {test.Accuracy:F3}"));

        chosen.Should().Be(new PhotoCategoryOptions().MinConfidence);
        AppSettingsMinConfidence().Should().Be(chosen);
        test.Accuracy.Should().BeGreaterThanOrEqualTo(0.9, "a suggestion that is shown should be right 9 times out of 10");
        test.Coverage.Should().BeGreaterThanOrEqualTo(0.75, "most photos should still get a suggestion");
    }

    [PhotoModelFact]
    public void The_same_photo_as_png_gets_the_same_category()
    {
        var file = photos.Rows.First(r => r.File.StartsWith("electronics-laptop", StringComparison.Ordinal)).File;
        var jpeg = File.ReadAllBytes(Path.Combine(Photos.Folder, file));

        var fromJpeg = photos.Suggester.Suggest(jpeg).Value;
        var fromPng = photos.Suggester.Suggest(Reencode(jpeg, SKEncodedImageFormat.Png)).Value;

        fromJpeg.Category.Should().Be(Category.Electronics);
        fromPng.Category.Should().Be(fromJpeg.Category);
        fromPng.Confidence.Should().BeApproximately(fromJpeg.Confidence, 0.03);
    }

    [PhotoModelFact]
    public void A_vector_has_512_values_and_length_one()
    {
        var vector = photos.Suggester.Embed(new float[3 * ClipImage.Size * ClipImage.Size]);

        vector.Should().HaveCount(512);
        Math.Sqrt(vector.Sum(v => (double)v * v)).Should().BeApproximately(1, 1e-4);
    }

    [PhotoModelFact]
    public void A_file_that_is_not_an_image_is_refused()
    {
        var result = photos.Suggester.Suggest("this is not a photo"u8.ToArray());

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Photo.InvalidFormat");
    }

    [PhotoModelFact]
    public void The_image_embedder_facet_returns_the_model_name_of_the_suggester()
    {
        IImageEmbedder embedder = photos.Suggester;

        embedder.ModelName.Should().Be(ClipPhotoCategorySuggester.ModelName);
    }

    [PhotoModelFact]
    public void The_image_embedder_facet_turns_a_photo_into_a_unit_vector_of_512_values()
    {
        var file = photos.Rows.First(r => r.File.StartsWith("electronics-laptop", StringComparison.Ordinal)).File;
        var jpeg = File.ReadAllBytes(Path.Combine(Photos.Folder, file));
        IImageEmbedder embedder = photos.Suggester;

        var result = embedder.Embed(jpeg);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().HaveCount(ImageEmbedding.Dimensions);
        Math.Sqrt(result.Value.Sum(v => (double)v * v)).Should().BeApproximately(1, 1e-4);
    }

    [PhotoModelFact]
    public void The_image_embedder_facet_refuses_bytes_that_are_not_an_image()
    {
        IImageEmbedder embedder = photos.Suggester;

        var result = embedder.Embed("this is not a photo"u8.ToArray());

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Photo.InvalidFormat");
    }

    [PhotoModelFact]
    public void Prompt_vectors_made_with_another_model_are_refused_at_start()
    {
        // Vectors of another model are in another space: comparing them with this model's photos would give
        // confident nonsense, so the API must not start with them.
        var folder = Path.Combine(Path.GetTempPath(), $"photo-prompts-{Guid.NewGuid():N}");
        Directory.CreateDirectory(folder);
        try
        {
            var json = File.ReadAllText(Path.Combine(TestPaths.MlDirectory, "models", PhotoCategoryPrompts.FileName))
                .Replace(ClipPhotoCategorySuggester.ModelName, "another-model@0000000", StringComparison.Ordinal);
            File.WriteAllText(Path.Combine(folder, PhotoCategoryPrompts.FileName), json);
            using var meters = new CampusMarketMeters();

            var create = () => new ClipPhotoCategorySuggester(
                Options.Create(new PhotoCategoryOptions { ModelPath = PhotoModelFactAttribute.ModelFolder }),
                Options.Create(new MlOptions { ModelsPath = folder }),
                new MetricsRegistry(meters, TimeProvider.System));

            create.Should().Throw<InvalidOperationException>().WithMessage("*another-model@0000000*--photo-prompts*");
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [PhotoTextModelFact]
    public void The_tokens_are_the_ones_of_the_reference_tokenizer()
    {
        // Ids from the tokenizer.json of the same model revision (Hugging Face tokenizers). Qualified
        // explicitly: both the API and the training project ship a ClipTokenizer so one name is ambiguous.
        var tokenizer = CampusMarket.ML.Training.ClipTokenizer.Load(PhotoModelFactAttribute.ModelFolder);

        tokenizer.TokenIds("a photo of a laptop.").Should().Equal(49406, 320, 1125, 539, 320, 10464, 269, 49407);
        tokenizer.TokenIds("a photo of electronic components like resistors and capacitors.").Should().Equal(
            49406, 320, 1125, 539, 9273, 16816, 789, 2152, 7178, 537, 24665, 22005, 269, 49407);
        tokenizer.TokenIds("a photo of a VR headset.").Should().Equal(49406, 320, 1125, 539, 320, 5921, 23883, 269, 49407);
        tokenizer.TokenIds("a photo of an Arduino board.").Should().Equal(49406, 320, 1125, 539, 550, 25398, 1972, 269, 49407);
    }

    [PhotoTextModelFact]
    public void The_committed_prompt_vectors_are_the_ones_the_text_model_gives_for_photo_prompts_json()
    {
        // Fails when ml/data/photo-prompts.json was changed without running the --photo-prompts step again.
        var tokenizer = CampusMarket.ML.Training.ClipTokenizer.Load(PhotoModelFactAttribute.ModelFolder);
        using var session = new InferenceSession(Path.Combine(PhotoModelFactAttribute.ModelFolder, "text_model.onnx"));
        var texts = JsonSerializer.Deserialize<Dictionary<string, string[]>>(
            File.ReadAllText(Path.Combine(TestPaths.MlDirectory, "data", "photo-prompts.json")))!;
        var expected = texts.SelectMany(t => t.Value.Select(text => (Enum.Parse<Category>(t.Key), text))).ToList();

        photos.Prompts.Model.Should().Be(ClipPhotoCategorySuggester.ModelName);
        photos.Prompts.Prompts.Select(p => (p.Category, p.Text)).Should().Equal(expected);
        foreach (var prompt in photos.Prompts.Prompts)
        {
            var text = string.Format(CultureInfo.InvariantCulture, PhotoPrompts.Template, prompt.Text);
            var vector = PhotoPrompts.Embed(session, tokenizer.TokenIds(text));
            vector.Zip(prompt.Vector, (a, b) => Math.Abs(a - b)).Max().Should().BeLessThan(1e-5f, prompt.Text);
        }
    }

    private static double Accuracy(IReadOnlyList<MulticlassPrediction> predictions) =>
        predictions.Count(p => p.Actual == p.Predicted) / (double)predictions.Count;

    private static double MostFrequentShare(IReadOnlyList<MulticlassPrediction> predictions) =>
        predictions.GroupBy(p => p.Actual).Max(g => g.Count()) / (double)predictions.Count;

    private static double AppSettingsMinConfidence()
    {
        var path = Path.Combine(TestPaths.MlDirectory, "..", "src", "CampusMarket.Api", "appsettings.json");
        using var json = JsonDocument.Parse(File.ReadAllText(path));
        return json.RootElement.GetProperty("Ml").GetProperty("PhotoCategory").GetProperty("MinConfidence").GetDouble();
    }

    private static byte[] Reencode(byte[] image, SKEncodedImageFormat format)
    {
        using var bitmap = SKBitmap.Decode(image);
        using var data = bitmap.Encode(format, 100);
        return data.ToArray();
    }

    public sealed record PhotoRow(string File, string Split, MulticlassPrediction Prediction);

    // The model is loaded and every photo is scored once for all the tests of the class.
    public sealed class Photos : IDisposable
    {
        public static readonly string Folder = Path.Combine(TestPaths.MlDirectory, "data", "photos");

        private readonly CampusMarketMeters _meters = new();

        public Photos()
        {
            Prompts = PhotoCategoryPrompts.Load(Path.Combine(TestPaths.MlDirectory, "models", PhotoCategoryPrompts.FileName));
            if (!PhotoModelFactAttribute.ModelExists)
                return;

            Suggester = new ClipPhotoCategorySuggester(
                Options.Create(new PhotoCategoryOptions { ModelPath = PhotoModelFactAttribute.ModelFolder }),
                Options.Create(new MlOptions { ModelsPath = Path.Combine(TestPaths.MlDirectory, "models") }),
                new MetricsRegistry(_meters, TimeProvider.System));

            // photos.csv: file,category,split,... (the first three cells never contain a comma)
            Rows = File.ReadLines(Path.Combine(TestPaths.MlDirectory, "data", "photos.csv")).Skip(1)
                .Select(line => line.Split(','))
                .Select(cells =>
                {
                    var suggestion = Suggester.Suggest(File.ReadAllBytes(Path.Combine(Folder, cells[0]))).Value;
                    return new PhotoRow(cells[0], cells[2],
                        new MulticlassPrediction(cells[1], suggestion.Category.ToString(), suggestion.Confidence));
                })
                .ToList();
        }

        public PhotoCategoryPrompts Prompts { get; }
        public ClipPhotoCategorySuggester Suggester { get; } = null!;
        public IReadOnlyList<PhotoRow> Rows { get; } = [];

        public IReadOnlyList<MulticlassPrediction> Predictions(string split) =>
            Rows.Where(r => r.Split == split).Select(r => r.Prediction).ToList();

        public void Dispose()
        {
            Suggester?.Dispose();
            _meters.Dispose();
        }
    }
}
