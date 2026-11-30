using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.Tokenizers;

namespace CampusMarket.ML.Training;

// "--photo-prompts": turns the short texts of ml/data/photo-prompts.json ("a laptop", "a lab coat"...) into
// CLIP vectors with the text part of the model, once, and writes them to ml/models/photo-category-prompts.json.
// The API compares the vector of a photo with these, so it only needs the image part of the model in memory.
// Needs ml/scripts/download-photo-model.sh --with-text. Why these texts: docs/ml/photo-category.md.
public static class PhotoPrompts
{
    public const string Template = "a photo of {0}.";
    public const string ModelName = "clip-vit-base-patch32-int8@6b7c523";
    public const string OutputFile = "photo-category-prompts.json";

    public static void Run(string mlDir, string modelsDir)
    {
        var modelFolder = Path.Combine(modelsDir, "photo-category");
        var promptsPath = Path.Combine(mlDir, "data", "photo-prompts.json");
        var texts = JsonSerializer.Deserialize<Dictionary<string, string[]>>(File.ReadAllText(promptsPath))!;

        var tokenizer = ClipTokenizer.Load(modelFolder);
        using var session = new InferenceSession(Path.Combine(modelFolder, "text_model.onnx"));

        var prompts = new List<object>();
        foreach (var (category, items) in texts)
        {
            foreach (var item in items)
            {
                var vector = Embed(session, tokenizer.TokenIds(string.Format(CultureInfo.InvariantCulture, Template, item)));
                prompts.Add(new { category, text = item, vector = vector.Select(v => Math.Round(v, 6)).ToArray() });
            }
        }

        var output = new { model = ModelName, template = Template, prompts };
        var path = Path.Combine(modelsDir, OutputFile);
        File.WriteAllText(path, JsonSerializer.Serialize(output));
        Console.WriteLine($"{prompts.Count} prompt vectors ({texts.Count} categories) written to {path}");
    }

    // The text_embeds output of the model, made length 1 (the API compares with a dot product).
    public static float[] Embed(InferenceSession session, long[] ids)
    {
        using var input = OrtValue.CreateTensorValueFromMemory(ids, [1, ids.Length]);
        using var outputs = session.Run(new RunOptions(), ["input_ids"], [input], ["text_embeds"]);
        var vector = outputs[0].GetTensorDataAsSpan<float>().ToArray();
        var norm = MathF.Sqrt(vector.Sum(v => v * v));
        return vector.Select(v => v / norm).ToArray();
    }
}

// The CLIP tokenizer: lower case, words / single digits / punctuation, then byte-pair merges with "</w>" at the
// end of a word, between <|startoftext|> and <|endoftext|>. Through the BpeTokenizer of Microsoft.ML.Tokenizers
// with the vocab.json and merges.txt of the same model revision; the ids are checked against the reference
// tokenizer in ML.Tests. Enough for the English texts of the prompts (plain ASCII).
public sealed partial class ClipTokenizer
{
    public const long StartOfText = 49406;
    public const long EndOfText = 49407;

    // Generated at compile time, with a timeout so that no input can keep it running.
    [GeneratedRegex(@"'s|'t|'re|'ve|'m|'ll|'d|\p{L}+|\p{N}|[^\s\p{L}\p{N}]+", RegexOptions.IgnoreCase, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Words();

    private readonly BpeTokenizer _bpe;

    private ClipTokenizer(BpeTokenizer bpe) => _bpe = bpe;

    public static ClipTokenizer Load(string folder)
    {
        var vocab = JsonSerializer.Deserialize<Dictionary<string, int>>(File.ReadAllText(Path.Combine(folder, "vocab.json")))!;
        // The first line of merges.txt is the "#version" header.
        var merges = File.ReadLines(Path.Combine(folder, "merges.txt")).Skip(1).Where(line => line.Length > 0).ToList();
        var options = new BpeOptions(vocab)
        {
            Merges = merges,
            EndOfWordSuffix = "</w>",
            PreTokenizer = new RegexPreTokenizer(Words(), null),
            Normalizer = new LowerCaseNormalizer()
        };
        return new ClipTokenizer(BpeTokenizer.Create(options));
    }

    public long[] TokenIds(string text) =>
        [StartOfText, .. _bpe.EncodeToIds(text).Select(id => (long)id), EndOfText];
}
