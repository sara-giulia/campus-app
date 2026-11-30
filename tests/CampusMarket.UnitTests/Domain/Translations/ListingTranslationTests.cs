using CampusMarket.Api.Domain.Translations;

namespace CampusMarket.UnitTests.Domain.Translations;

public class ListingTranslationTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 29, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Given_Values_When_Creating_Then_SetsEveryProperty()
    {
        var listingId = Guid.NewGuid();

        var translation = ListingTranslation.Create(listingId, "en", "Algebra book", "Good condition", "ro", "abc", Now);

        translation.ListingId.Should().Be(listingId);
        translation.TargetLanguage.Should().Be("en");
        translation.Title.Should().Be("Algebra book");
        translation.Description.Should().Be("Good condition");
        translation.SourceLanguage.Should().Be("ro");
        translation.SourceHash.Should().Be("abc");
        translation.CreatedAt.Should().Be(Now);
    }

    [Theory]
    [InlineData("en", "en", true)]
    [InlineData("EN", "en", true)]
    [InlineData("en", "EN", true)]
    [InlineData("ro", "en", false)]
    public void Given_Languages_When_CheckingIsOriginal_Then_ComparesIgnoringCase(string source, string target, bool expected)
    {
        var translation = ListingTranslation.Create(Guid.NewGuid(), target, "t", null, source, "h", Now);

        translation.IsOriginal.Should().Be(expected);
    }

    [Fact]
    public void Given_Text_When_Hashing_Then_Is64HexCharsAndStable()
    {
        var hash = ListingTranslation.HashOf("Algebra book", "Good condition");

        hash.Should().MatchRegex("^[0-9a-f]{64}$");
        ListingTranslation.HashOf("Algebra book", "Good condition").Should().Be(hash);
    }

    [Fact]
    public void Given_ChangedTitleOrDescription_When_Hashing_Then_HashDiffers()
    {
        var hash = ListingTranslation.HashOf("Algebra book", "Good condition");

        ListingTranslation.HashOf("Algebra books", "Good condition").Should().NotBe(hash);
        ListingTranslation.HashOf("Algebra book", "Good conditions").Should().NotBe(hash);
        ListingTranslation.HashOf("Algebra book", null).Should().NotBe(hash);
    }

    [Fact]
    public void Given_NullAndEmptyDescription_When_Hashing_Then_BothAreHashedTheSame()
    {
        // "{title}\n{description}": null and "" both give an empty description part.
        ListingTranslation.HashOf("Algebra book", null).Should().Be(ListingTranslation.HashOf("Algebra book", ""));
    }
}
