using CampusMarket.Api.Infrastructure.ML;
using Microsoft.ML;

namespace CampusMarket.IntegrationTests.Infrastructure;

// Real ML.NET models (they load) whose output fails the check ActiveModelRegistry makes after loading a model.
// No training: ValueMapping turns the empty Description of the check's input into fixed output columns.
public static class TestMlModels
{
    // The registry's check input has an empty Description, for both models.
    private static readonly string CheckDescription = string.Empty;

    // PredictedLabel is "Banana", which is not a Category; Score has one value.
    public static byte[] CategoryWithUnknownLabel() => Category("Banana", [1f]);

    // PredictedLabel is a known Category, but Score is empty.
    public static byte[] CategoryWithEmptyScore() => Category("Textbook", []);

    // Probability is the given value (NaN, below 0 or above 1 make the model invalid).
    public static byte[] SpamWithProbability(float probability)
    {
        var ml = new MLContext(seed: 0);
        var data = ml.Data.LoadFromEnumerable(new[] { new SpamInput() });
        var pipeline = ml.Transforms.Conversion.MapValue("PredictedLabel", Pair(false), nameof(SpamInput.Description))
            .Append(ml.Transforms.Conversion.MapValue("Probability", Pair(probability), nameof(SpamInput.Description)));
        return Save(ml, pipeline.Fit(data), data);
    }

    private static byte[] Category(string label, float[] score)
    {
        var ml = new MLContext(seed: 0);
        var data = ml.Data.LoadFromEnumerable(new[] { new CategoryInput() });
        var pipeline = ml.Transforms.Conversion.MapValue("PredictedLabel", Pair(label), nameof(CategoryInput.Description))
            .Append(ml.Transforms.Conversion.MapValue("Score", Pair(score), nameof(CategoryInput.Description)));
        return Save(ml, pipeline.Fit(data), data);
    }

    private static KeyValuePair<string, T>[] Pair<T>(T value) => [new(CheckDescription, value)];

    private static byte[] Save(MLContext ml, ITransformer model, IDataView data)
    {
        using var stream = new MemoryStream();
        ml.Model.Save(model, data.Schema, stream);
        return stream.ToArray();
    }
}
