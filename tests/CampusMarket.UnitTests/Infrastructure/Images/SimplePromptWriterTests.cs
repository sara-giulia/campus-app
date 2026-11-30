using CampusMarket.Api.Common.Images;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.Photos;
using CampusMarket.Api.Infrastructure.Images;

namespace CampusMarket.UnitTests.Infrastructure.Images;

public class SimplePromptWriterTests
{
    [Fact]
    public async Task Given_ListingWithKnownNoun_When_Writing_Then_ReturnsTheSimplePrompt()
    {
        var writer = new SimplePromptWriter();
        var prompt = new ImagePrompt("Vând pisică", null, Category.Other, "Altele");

        var text = await writer.WriteAsync(prompt);

        text.Should().Be($"simple flat cartoon illustration of a cat, {IllustrationPrompt.Style}");
    }

    [Fact]
    public async Task Given_ListingWithoutKnownWord_When_Writing_Then_UsesDescriptionThenCategory()
    {
        var writer = new SimplePromptWriter();
        var prompt = new ImagePrompt("Ceva frumos", "Ceva util", Category.Electronics, "Electronice");

        var text = await writer.WriteAsync(prompt, CancellationToken.None);

        text.Should().Be(IllustrationPrompt.Simple("Ceva frumos", "Ceva util", Category.Electronics));
        text.Should().Contain("an electronic gadget");
    }
}
