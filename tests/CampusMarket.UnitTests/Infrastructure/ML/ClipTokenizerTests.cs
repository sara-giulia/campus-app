using System.Text.Json;
using CampusMarket.Api.Common.Categories;
using CampusMarket.Api.Infrastructure.ML;

namespace CampusMarket.UnitTests.Infrastructure.ML;

// A tiny BPE vocab + merges big enough for ClipTokenizer.Load → TokenIds to run end to end without the real model.
public sealed class ClipTokenizerTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"clip-tokenizer-{Guid.NewGuid():N}");

    public ClipTokenizerTests() => Directory.CreateDirectory(_folder);

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void Given_VocabAndMergesPresent_When_CheckingFiles_Then_ReturnsTrue()
    {
        File.WriteAllText(Path.Combine(_folder, ClipTokenizer.VocabFile), "{}");
        File.WriteAllText(Path.Combine(_folder, ClipTokenizer.MergesFile), "#version: 0.2");

        ClipTokenizer.FilesExist(_folder).Should().BeTrue();
    }

    [Fact]
    public void Given_VocabMissing_When_CheckingFiles_Then_ReturnsFalse()
    {
        File.WriteAllText(Path.Combine(_folder, ClipTokenizer.MergesFile), "#version: 0.2");

        ClipTokenizer.FilesExist(_folder).Should().BeFalse();
    }

    [Fact]
    public void Given_MergesMissing_When_CheckingFiles_Then_ReturnsFalse()
    {
        File.WriteAllText(Path.Combine(_folder, ClipTokenizer.VocabFile), "{}");

        ClipTokenizer.FilesExist(_folder).Should().BeFalse();
    }

    [Fact]
    public void Given_TinyVocab_When_Tokenising_Then_WrapsIdsInStartAndEnd()
    {
        WriteTinyVocab();

        var tokenizer = ClipTokenizer.Load(_folder);
        var ids = tokenizer.TokenIds("ab");

        ids.First().Should().Be(ClipTokenizer.StartOfText);
        ids.Last().Should().Be(ClipTokenizer.EndOfText);
        ids.Length.Should().BeGreaterThan(2);
    }

    [Fact]
    public void Given_PhotoCategoryOptions_When_CheckingClipTextEmbedderFiles_Then_NeedsOnnxAndTokenizerFiles()
    {
        var options = new PhotoCategoryOptions { ModelPath = _folder };

        ClipTextEmbedder.FilesExist(options).Should().BeFalse();

        File.WriteAllText(Path.Combine(_folder, ClipTextEmbedder.ModelFile), "");
        ClipTextEmbedder.FilesExist(options).Should().BeFalse("the tokenizer files are missing");

        File.WriteAllText(Path.Combine(_folder, ClipTokenizer.VocabFile), "{}");
        File.WriteAllText(Path.Combine(_folder, ClipTokenizer.MergesFile), "#version: 0.2");
        ClipTextEmbedder.FilesExist(options).Should().BeTrue();
    }

    private void WriteTinyVocab()
    {
        // Enough tokens for BpeTokenizer to encode "ab" after lower-casing: individual chars with "</w>" and a merged form.
        var vocab = new Dictionary<string, int>
        {
            ["<|startoftext|>"] = (int)ClipTokenizer.StartOfText,
            ["<|endoftext|>"] = (int)ClipTokenizer.EndOfText,
            ["a"] = 1,
            ["b"] = 2,
            ["a</w>"] = 3,
            ["b</w>"] = 4,
            ["ab</w>"] = 5
        };
        File.WriteAllText(Path.Combine(_folder, ClipTokenizer.VocabFile), JsonSerializer.Serialize(vocab));
        File.WriteAllText(Path.Combine(_folder, ClipTokenizer.MergesFile), "#version: 0.2\na b</w>");
    }
}
