using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using CampusMarket.ML.Pipelines;

namespace CampusMarket.ML.Training;

// Writes <model-file>.json beside each saved .zip. The JSON is small, sorted
// alphabetically by key (ordinal) and every metric uses a fixed number of
// decimal places, so a `git diff` between two runs only highlights real
// differences and not float formatting.
public static class ModelMetadata
{
    private const int MetricDecimals = 6;
    private const string DateFormat = "yyyy-MM-ddTHH:mm:ssZ";
    public const string DefaultSplitDescription = "70/15/15 grouped by TemplateId";

    // How many rows the three parts of the split hold.
    public sealed record DatasetCounts(int Train, int Validation, int Test);

    // Everything one model's .json needs: which model, how it was trained, which data it saw and the
    // metrics on the test part. Settings and Split have defaults so a caller only has to set what differs.
    public sealed record Input(
        string ModelFilePath,
        string ModelName,
        string Algorithm,
        IReadOnlyDictionary<string, double> TestMetrics,
        string CsvPath,
        DatasetCounts Rows,
        IReadOnlyDictionary<string, double>? Settings = null,
        string Split = DefaultSplitDescription);

    public static void Save(Input input)
    {
        var json = Build(input, DateTimeOffset.UtcNow);
        var jsonPath = Path.ChangeExtension(input.ModelFilePath, ".json");
        File.WriteAllText(jsonPath, json);
    }

    public static string Build(Input input, DateTimeOffset trainedAt)
    {
        var sha = ComputeSha256(input.CsvPath);
        var trainedAtText = trainedAt.ToUniversalTime().ToString(DateFormat, CultureInfo.InvariantCulture);
        var gitCommit = Environment.GetEnvironmentVariable("GITHUB_SHA");

        var sb = new StringBuilder();
        sb.Append('{').Append('\n');

        AppendString(sb, 1, "algorithm", input.Algorithm, comma: true);

        sb.Append(Indent(1)).Append("\"dataset\": {").Append('\n');
        AppendInt(sb, 2, "rowCountTest", input.Rows.Test, comma: true);
        AppendInt(sb, 2, "rowCountTrain", input.Rows.Train, comma: true);
        AppendInt(sb, 2, "rowCountValidation", input.Rows.Validation, comma: true);
        AppendString(sb, 2, "sha256", sha, comma: false);
        sb.Append(Indent(1)).Append("},").Append('\n');

        AppendStringOrNull(sb, 1, "gitCommit", gitCommit, comma: true);
        AppendString(sb, 1, "modelFileName", Path.GetFileName(input.ModelFilePath), comma: true);
        AppendString(sb, 1, "modelName", input.ModelName, comma: true);
        AppendInt(sb, 1, "seed", DatasetSplit.Seed, comma: true);

        // Values chosen during training that the API must use (only models that have some).
        if (input.Settings is { Count: > 0 })
            AppendDoubles(sb, "settings", input.Settings);

        AppendString(sb, 1, "split", input.Split, comma: true);

        AppendDoubles(sb, "testMetrics", input.TestMetrics);

        AppendString(sb, 1, "trainedAt", trainedAtText, comma: false);

        sb.Append('}').Append('\n');
        return sb.ToString();
    }

    private static string Indent(int level) => new(' ', level * 2);

    // A nested object of numbers, keys sorted (ordinal), followed by a comma.
    private static void AppendDoubles(StringBuilder sb, string name, IReadOnlyDictionary<string, double> values)
    {
        sb.Append(Indent(1)).Append('"').Append(name).Append("\": {").Append('\n');
        var sortedKeys = values.Keys.OrderBy(k => k, StringComparer.Ordinal).ToList();
        for (var i = 0; i < sortedKeys.Count; i++)
        {
            var key = sortedKeys[i];
            AppendDouble(sb, 2, key, values[key], comma: i < sortedKeys.Count - 1);
        }
        sb.Append(Indent(1)).Append("},").Append('\n');
    }

    private static void AppendString(StringBuilder sb, int indent, string key, string value, bool comma)
    {
        sb.Append(Indent(indent)).Append('"').Append(key).Append("\": \"").Append(Escape(value)).Append('"');
        if (comma) sb.Append(',');
        sb.Append('\n');
    }

    private static void AppendStringOrNull(StringBuilder sb, int indent, string key, string? value, bool comma)
    {
        sb.Append(Indent(indent)).Append('"').Append(key).Append("\": ");
        if (value is null)
        {
            sb.Append("null");
        }
        else
        {
            sb.Append('"').Append(Escape(value)).Append('"');
        }
        if (comma) sb.Append(',');
        sb.Append('\n');
    }

    private static void AppendInt(StringBuilder sb, int indent, string key, int value, bool comma)
    {
        sb.Append(Indent(indent)).Append('"').Append(key).Append("\": ")
            .Append(value.ToString(CultureInfo.InvariantCulture));
        if (comma) sb.Append(',');
        sb.Append('\n');
    }

    private static void AppendDouble(StringBuilder sb, int indent, string key, double value, bool comma)
    {
        var rounded = Math.Round(value, MetricDecimals, MidpointRounding.AwayFromZero);
        var text = rounded.ToString("0." + new string('0', MetricDecimals), CultureInfo.InvariantCulture);
        sb.Append(Indent(indent)).Append('"').Append(key).Append("\": ").Append(text);
        if (comma) sb.Append(',');
        sb.Append('\n');
    }

    private static string Escape(string value)
    {
        var sb = new StringBuilder(value.Length);
        foreach (var character in value)
        {
            switch (character)
            {
                case '\\': sb.Append("\\\\"); break;
                case '"': sb.Append("\\\""); break;
                case '\b': sb.Append("\\b"); break;
                case '\f': sb.Append("\\f"); break;
                case '\n': sb.Append("\\n"); break;
                case '\r': sb.Append("\\r"); break;
                case '\t': sb.Append("\\t"); break;
                default:
                    if (character < 0x20)
                        sb.Append("\\u").Append(((int)character).ToString("x4", CultureInfo.InvariantCulture));
                    else
                        sb.Append(character);
                    break;
            }
        }
        return sb.ToString();
    }

    private static string ComputeSha256(string path)
    {
        using var stream = File.OpenRead(path);
        var hash = SHA256.HashData(stream);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }
}
