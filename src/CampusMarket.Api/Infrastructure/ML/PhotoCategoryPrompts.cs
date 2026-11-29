using System.Text.Json;
using System.Text.Json.Serialization;
using CampusMarket.Api.Domain.Listings;

namespace CampusMarket.Api.Infrastructure.ML;

// The CLIP vectors of short texts that describe what is sold in each category ("a photo of a laptop.",
// "a photo of a lab coat."...), made once by `dotnet run --project ml/CampusMarket.ML.Training -- --photo-prompts`
// from ml/data/photo-prompts.json and committed as ml/models/photo-category-prompts.json. So the API keeps only
// the image part of CLIP in memory.
public sealed class PhotoCategoryPrompts
{
    public const string FileName = "photo-category-prompts.json";

    // The scale CLIP was trained with: similarity x 100 before the softmax.
    public const double LogitScale = 100;

    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public required string Model { get; init; }
    public required IReadOnlyList<PromptVector> Prompts { get; init; }

    public static PhotoCategoryPrompts Load(string path) =>
        JsonSerializer.Deserialize<PhotoCategoryPrompts>(File.ReadAllText(path), Json)
        ?? throw new InvalidOperationException($"{path} is empty.");

    // The probability of every category for a photo vector of length 1: a softmax over all the texts, then
    // the probabilities of the texts of one category added up ("a laptop" and "a smartphone" both count for
    // Electronics). Every category is in the result, the ones without a text with 0.
    public IReadOnlyDictionary<Category, double> Score(ReadOnlySpan<float> image)
    {
        var logits = new double[Prompts.Count];
        for (var i = 0; i < Prompts.Count; i++)
        {
            var vector = Prompts[i].Vector;
            double dot = 0;
            for (var j = 0; j < vector.Length; j++)
                dot += vector[j] * image[j];
            logits[i] = LogitScale * dot;
        }

        var max = logits.Max();
        var weights = logits.Select(l => Math.Exp(l - max)).ToArray();
        var total = weights.Sum();

        var scores = Enum.GetValues<Category>().ToDictionary(c => c, _ => 0.0);
        for (var i = 0; i < Prompts.Count; i++)
            scores[Prompts[i].Category] += weights[i] / total;
        return scores;
    }
}

public sealed record PromptVector(Category Category, string Text, float[] Vector);
