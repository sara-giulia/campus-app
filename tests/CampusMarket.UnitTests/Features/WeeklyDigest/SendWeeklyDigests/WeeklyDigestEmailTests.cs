using System.Globalization;
using CampusMarket.Api.Features.WeeklyDigest.SendWeeklyDigests;

namespace CampusMarket.UnitTests.Features.WeeklyDigest.SendWeeklyDigests;

public class WeeklyDigestEmailTests
{
    private const string BaseUrl = "https://campus.example/";
    private const string PriceChangesTitle = "Favorite cu preț modificat";
    private const string NewListingsTitle = "Anunțuri noi din căutările salvate";
    private const string LostOffersTitle = "Oferte pierdute";
    private static readonly Guid FavoriteId = new("11111111-1111-1111-1111-111111111111");
    private static readonly Guid MatchId = new("22222222-2222-2222-2222-222222222222");
    private static readonly Guid LostId = new("33333333-3333-3333-3333-333333333333");

    private static WeeklyDigestContent FullContent(string name = "Ana Pop", string favoriteTitle = "Casio calculator") => new(
        name,
        [new DigestPriceChange(FavoriteId, favoriteTitle, 25m, 20m)],
        [new DigestListing(MatchId, "Lab coat", 12.5m)],
        [new DigestLostOffer(LostId, "Desk lamp", 1000m)]);

    private static WeeklyDigestContent EmptyContent() => new("Ana Pop", [], [], []);

    private static WeeklyDigestContent NewListingsOnly(int count) => new(
        "Ana Pop",
        [],
        Enumerable.Range(1, count)
            .Select(i => new DigestListing(new Guid($"00000000-0000-0000-0000-{i:D12}"), $"Book {i:D2}", i))
            .ToList(),
        []);

    private static string Lines(params string[] lines) => string.Join(Environment.NewLine, lines) + Environment.NewLine;

    [Fact]
    public void Given_Subject_When_Reading_Then_IsTheRomanianSubject()
    {
        var subject = WeeklyDigestEmail.Subject;

        subject.Should().Be("Rezumatul tău săptămânal CampusMarket");
    }

    [Fact]
    public void Given_NewsOfEveryKind_When_WritingText_Then_HasGreetingTheThreeSectionsInOrderAndTheProfileLink()
    {
        var content = FullContent();

        var text = WeeklyDigestEmail.Text(content, BaseUrl);

        text.Should().Be(Lines(
            "Salut Ana Pop,",
            "",
            "Iată ce s-a întâmplat pe CampusMarket săptămâna aceasta.",
            "",
            PriceChangesTitle,
            $"- Casio calculator: 25 lei -> 20 lei (https://campus.example/listings/{FavoriteId})",
            "",
            NewListingsTitle,
            $"- Lab coat: 12.5 lei (https://campus.example/listings/{MatchId})",
            "",
            LostOffersTitle,
            $"- Desk lamp: oferta ta de 1000 lei nu a fost acceptată (https://campus.example/listings/{LostId})",
            "",
            "Poți opri acest email din profil: https://campus.example/profile"));
    }

    [Fact]
    public void Given_NoNews_When_WritingText_Then_HasOnlyGreetingAndProfileLink()
    {
        var content = EmptyContent();

        var text = WeeklyDigestEmail.Text(content, BaseUrl);

        text.Should().Be(Lines(
            "Salut Ana Pop,",
            "",
            "Iată ce s-a întâmplat pe CampusMarket săptămâna aceasta.",
            "",
            "Poți opri acest email din profil: https://campus.example/profile"));
    }

    [Fact]
    public void Given_OnlyNewListings_When_WritingText_Then_LeavesTheOtherSectionsOut()
    {
        var content = NewListingsOnly(1);

        var text = WeeklyDigestEmail.Text(content, BaseUrl);

        text.Should().Contain(NewListingsTitle);
        text.Should().NotContain(PriceChangesTitle);
        text.Should().NotContain(LostOffersTitle);
    }

    [Fact]
    public void Given_ElevenItemsInASection_When_WritingText_Then_ShowsTenAndTheRestAsACount()
    {
        var content = NewListingsOnly(11);

        var text = WeeklyDigestEmail.Text(content, BaseUrl);

        text.Should().Contain("/listings/", Exactly.Times(10));
        text.Should().Contain("- Book 10: 10 lei");
        text.Should().NotContain("Book 11");
        text.Should().Contain("- și încă 1" + Environment.NewLine);
    }

    [Fact]
    public void Given_TenItemsInASection_When_WritingText_Then_ShowsAllWithoutACount()
    {
        var content = NewListingsOnly(10);

        var text = WeeklyDigestEmail.Text(content, BaseUrl);

        text.Should().Contain("/listings/", Exactly.Times(10));
        text.Should().NotContain("și încă");
    }

    [Theory]
    [InlineData("https://campus.example")]
    [InlineData("https://campus.example/")]
    public void Given_BaseUrlWithOrWithoutSlash_When_WritingText_Then_LinksHaveASingleSlash(string baseUrl)
    {
        var content = FullContent();

        var text = WeeklyDigestEmail.Text(content, baseUrl);

        text.Should().Contain($"(https://campus.example/listings/{MatchId})");
        text.Should().Contain("profil: https://campus.example/profile");
        text.Should().NotContain("example//");
    }

    [Fact]
    public void Given_NewsOfEveryKind_When_WritingHtml_Then_IsADocumentWithTheSubjectAndGreeting()
    {
        var content = FullContent();

        var html = WeeklyDigestEmail.Html(content, BaseUrl);

        html.Should().StartWith("<!DOCTYPE html><html lang=\"ro\"><head><meta charset=\"utf-8\"><title>Rezumatul tău săptămânal CampusMarket</title>");
        html.Should().EndWith("</div></body></html>");
        html.Should().Contain("<p style=\"margin:0 0 16px;\">Salut Ana Pop,</p>");
        html.Should().Contain("Iată ce s-a întâmplat pe CampusMarket săptămâna aceasta.");
    }

    [Fact]
    public void Given_NewsOfEveryKind_When_WritingHtml_Then_SectionsAreInOrder()
    {
        var content = FullContent();

        var html = WeeklyDigestEmail.Html(content, BaseUrl);

        html.IndexOf(PriceChangesTitle, StringComparison.Ordinal).Should().BePositive();
        html.IndexOf(PriceChangesTitle, StringComparison.Ordinal).Should().BeLessThan(html.IndexOf(NewListingsTitle, StringComparison.Ordinal));
        html.IndexOf(NewListingsTitle, StringComparison.Ordinal).Should().BeLessThan(html.IndexOf(LostOffersTitle, StringComparison.Ordinal));
    }

    [Fact]
    public void Given_PriceChange_When_WritingHtml_Then_LinksTheListingAndStrikesTheOldPrice()
    {
        var content = FullContent();

        var html = WeeklyDigestEmail.Html(content, BaseUrl);

        html.Should().Contain(
            $"<li style=\"margin:0 0 6px;\"><a href=\"https://campus.example/listings/{FavoriteId}\" style=\"color:#0071e3;\">Casio calculator</a>: <s>25 lei</s> &rarr; <strong>20 lei</strong></li>");
    }

    [Fact]
    public void Given_NewListing_When_WritingHtml_Then_LinksTheListingWithItsPrice()
    {
        var content = FullContent();

        var html = WeeklyDigestEmail.Html(content, BaseUrl);

        html.Should().Contain(
            $"<a href=\"https://campus.example/listings/{MatchId}\" style=\"color:#0071e3;\">Lab coat</a>: <strong>12.5 lei</strong></li>");
    }

    [Fact]
    public void Given_LostOffer_When_WritingHtml_Then_LinksTheListingWithTheAmount()
    {
        var content = FullContent();

        var html = WeeklyDigestEmail.Html(content, BaseUrl);

        html.Should().Contain(
            $"<a href=\"https://campus.example/listings/{LostId}\" style=\"color:#0071e3;\">Desk lamp</a>: oferta ta de 1000 lei nu a fost acceptată</li>");
    }

    [Theory]
    [InlineData("https://campus.example")]
    [InlineData("https://campus.example/")]
    public void Given_BaseUrlWithOrWithoutSlash_When_WritingHtml_Then_LinksTheProfileWithASingleSlash(string baseUrl)
    {
        var content = FullContent();

        var html = WeeklyDigestEmail.Html(content, baseUrl);

        html.Should().Contain("<a href=\"https://campus.example/profile\" style=\"color:#6e6e73;\">Îl poți opri din profil</a>.</p>");
        html.Should().NotContain("example//");
    }

    [Fact]
    public void Given_NoNews_When_WritingHtml_Then_HasNoSection()
    {
        var content = EmptyContent();

        var html = WeeklyDigestEmail.Html(content, BaseUrl);

        html.Should().NotContain("<h2");
        html.Should().NotContain("<ul");
        html.Should().Contain("Îl poți opri din profil");
    }

    [Fact]
    public void Given_OnlyNewListings_When_WritingHtml_Then_LeavesTheOtherSectionsOut()
    {
        var content = NewListingsOnly(1);

        var html = WeeklyDigestEmail.Html(content, BaseUrl);

        html.Should().Contain($"<h2 style=\"font-size:17px;margin:24px 0 8px;\">{NewListingsTitle}</h2>");
        html.Should().Contain("<h2", Exactly.Once());
        html.Should().NotContain(PriceChangesTitle);
        html.Should().NotContain(LostOffersTitle);
    }

    [Fact]
    public void Given_ElevenItemsInASection_When_WritingHtml_Then_ShowsTenAndTheRestAsACount()
    {
        var content = NewListingsOnly(11);

        var html = WeeklyDigestEmail.Html(content, BaseUrl);

        html.Should().Contain("/listings/", Exactly.Times(10));
        html.Should().Contain("<li", Exactly.Times(11));
        html.Should().Contain(">Book 10</a>");
        html.Should().NotContain("Book 11");
        html.Should().Contain("<li style=\"margin:0 0 6px;\">și încă 1</li></ul>");
    }

    [Fact]
    public void Given_TenItemsInASection_When_WritingHtml_Then_ShowsAllWithoutACount()
    {
        var content = NewListingsOnly(10);

        var html = WeeklyDigestEmail.Html(content, BaseUrl);

        html.Should().Contain("<li", Exactly.Times(10));
        html.Should().NotContain("și încă");
    }

    [Fact]
    public void Given_NameWithMarkup_When_WritingHtml_Then_TheNameIsEncoded()
    {
        var content = FullContent(name: "<b>Ana</b>");

        var html = WeeklyDigestEmail.Html(content, BaseUrl);

        html.Should().Contain("Salut &lt;b&gt;Ana&lt;/b&gt;,");
        html.Should().NotContain("<b>");
    }

    [Fact]
    public void Given_TitleWithMarkup_When_WritingHtml_Then_TheTitleIsEncoded()
    {
        var content = FullContent(favoriteTitle: "<script>alert(1)</script> & co");

        var html = WeeklyDigestEmail.Html(content, BaseUrl);

        html.Should().Contain(">&lt;script&gt;alert(1)&lt;/script&gt; &amp; co</a>");
        html.Should().NotContain("<script>");
    }

    [Theory]
    [InlineData("1000", "1000 lei")]
    [InlineData("12.5", "12.5 lei")]
    [InlineData("12.50", "12.5 lei")]
    [InlineData("7.00", "7 lei")]
    [InlineData("0.99", "0.99 lei")]
    public void Given_Amount_When_FormattingInLei_Then_UsesInvariantCultureWithoutTrailingZeros(string amount, string expected)
    {
        var value = decimal.Parse(amount, CultureInfo.InvariantCulture);

        var lei = WeeklyDigestEmail.Lei(value);

        lei.Should().Be(expected);
    }
}
