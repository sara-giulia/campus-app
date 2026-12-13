using CampusMarket.Api.Common.Translation;
using CampusMarket.Api.Infrastructure.Translation;
using Microsoft.Extensions.Options;

namespace CampusMarket.UnitTests.Infrastructure.Translation;

public class TranslatorsAndQueueTests
{
    [Fact]
    public async Task Given_EnglishTarget_When_FakeTranslating_Then_PrefixAndRomanianSource()
    {
        var result = await new FakeTranslator().TranslateAsync("Manual", "Stare buna", "en");

        result.Should().Be(new TranslatedText("[EN] Manual", "[EN] Stare buna", "RO"));
    }

    [Fact]
    public async Task Given_RomanianTarget_When_FakeTranslating_Then_PrefixAndEnglishSource()
    {
        var result = await new FakeTranslator().TranslateAsync("Book", "Good", "ro");

        result.Should().Be(new TranslatedText("[RO] Book", "[RO] Good", "EN"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public async Task Given_BlankDescription_When_FakeTranslating_Then_DescriptionIsUnchanged(string? description)
    {
        var result = await new FakeTranslator().TranslateAsync("Manual", description, "en");

        result.Description.Should().Be(description);
    }

    [Fact]
    public async Task When_UnavailableTranslating_Then_AlwaysThrows()
    {
        var act = () => new UnavailableTranslator().TranslateAsync("Manual", null, "en");

        await act.Should().ThrowAsync<TranslationUnavailableException>().WithMessage("*DEEPL_API_KEY*");
    }

    private static async Task<List<Guid>> ReadAsync(TranslationQueue queue)
    {
        var read = new List<Guid>();
        await foreach (var id in queue.ReadAllAsync())
            read.Add(id);
        return read;
    }

    [Fact]
    public async Task Given_BackgroundDisabled_When_Enqueuing_Then_NothingIsRead()
    {
        var queue = new TranslationQueue(Options.Create(new TranslationOptions { IsBackgroundEnabled = false }));

        queue.Enqueue(Guid.NewGuid());
        queue.Complete();

        (await ReadAsync(queue)).Should().BeEmpty();
    }

    [Fact]
    public async Task Given_BackgroundEnabled_When_Enqueuing_Then_IdsComeOutInOrderUntilComplete()
    {
        var queue = new TranslationQueue(Options.Create(new TranslationOptions { IsBackgroundEnabled = true }));
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();

        queue.Enqueue(first);
        queue.Enqueue(second);
        queue.Complete();

        (await ReadAsync(queue)).Should().Equal(first, second);
    }
}
