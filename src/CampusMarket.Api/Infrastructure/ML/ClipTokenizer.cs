using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.ML.Tokenizers;

namespace CampusMarket.Api.Infrastructure.ML;

// The CLIP tokenizer: lower case, words / single digits / punctuation, then byte-pair merges with "</w>" at the
// end of a word, between <|startoftext|> (49406) and <|endoftext|> (49407). Through the BpeTokenizer of
// Microsoft.ML.Tokenizers with the vocab.json and merges.txt of the same model revision; the ids are checked
// against the reference tokenizer in ML.Tests. Enough for the English and Romanian texts in listing titles (plain ASCII
// after folding diacritics; non-ASCII glyphs fall back to the BPE's byte-level fallback).
// Kept in sync with ml/CampusMarket.ML.Training/PhotoPrompts.cs: the training uses the same tokenizer to vectorise
// the category prompts, and the two paths must produce identical ids for the same text.
public sealed partial class ClipTokenizer
{
    public const long StartOfText = 49406;
    public const long EndOfText = 49407;

    public const string VocabFile = "vocab.json";
    public const string MergesFile = "merges.txt";

    // Generated at compile time, with a timeout so that no input can keep it running.
    [GeneratedRegex(@"'s|'t|'re|'ve|'m|'ll|'d|\p{L}+|\p{N}|[^\s\p{L}\p{N}]+", RegexOptions.IgnoreCase, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Words();

    private readonly BpeTokenizer _bpe;

    private ClipTokenizer(BpeTokenizer bpe) => _bpe = bpe;

    public static bool FilesExist(string folder) =>
        File.Exists(Path.Combine(folder, VocabFile)) && File.Exists(Path.Combine(folder, MergesFile));

    public static ClipTokenizer Load(string folder)
    {
        var vocab = JsonSerializer.Deserialize<Dictionary<string, int>>(File.ReadAllText(Path.Combine(folder, VocabFile)))!;
        // The first line of merges.txt is the "#version" header.
        var merges = File.ReadLines(Path.Combine(folder, MergesFile)).Skip(1).Where(line => line.Length > 0).ToList();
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
