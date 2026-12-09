using CampusMarket.Api.Common.Translation;
using CampusMarket.Api.Infrastructure.Translation;
using CampusMarket.UnitTests.Fakes;

namespace CampusMarket.UnitTests.Common.Translation;

// ITranslator.IsAvailable: true by default (a translator does not have to say it), false only for
// UnavailableTranslator. The startup backfill reads it instead of checking the type.
public sealed class TranslatorAvailabilityTests
{
    [Fact]
    public void Given_TranslatorThatDoesNotOverrideIt_When_ReadingIsAvailable_Then_IsTrue()
    {
        ITranslator translator = new MinimalTranslator();

        translator.IsAvailable.Should().BeTrue();
    }

    [Fact]
    public void Given_StubTranslator_When_ReadingIsAvailable_Then_IsTrue()
    {
        ITranslator translator = new StubTranslator();

        translator.IsAvailable.Should().BeTrue();
    }

    [Fact]
    public void Given_FakeTranslator_When_ReadingIsAvailable_Then_IsTrue()
    {
        ITranslator translator = new FakeTranslator();

        translator.IsAvailable.Should().BeTrue();
    }

    [Fact]
    public void Given_UnavailableTranslator_When_ReadingIsAvailable_Then_IsFalse()
    {
        ITranslator translator = new UnavailableTranslator();

        translator.IsAvailable.Should().BeFalse();
    }

    // Implements only TranslateAsync, so IsAvailable comes from the interface.
    private sealed class MinimalTranslator : ITranslator
    {
        public Task<TranslatedText> TranslateAsync(
            string title, string? description, string targetLanguage, CancellationToken ct = default) =>
            Task.FromResult(new TranslatedText(title, description, "RO"));
    }
}
