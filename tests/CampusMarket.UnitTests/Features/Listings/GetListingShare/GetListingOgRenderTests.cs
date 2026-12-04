using CampusMarket.Api.Features.Listings.GetListingShare;

namespace CampusMarket.UnitTests.Features.Listings.GetListingShare;

public class GetListingOgRenderTests
{
    private static readonly Guid ListingId = new("aaaaaaaa-1111-2222-3333-444444444444");
    private const string CanonicalUrl = "http://localhost:5173/listings/aaaaaaaa-1111-2222-3333-444444444444";
    private const string OgUrl = "http://localhost:5173/api/v1/listings/aaaaaaaa-1111-2222-3333-444444444444/og";
    private const string ImageUrl = "http://localhost:5173/api/v1/photos/bbbbbbbb-1111-2222-3333-444444444444";

    [Fact]
    public void Given_ListingWithDescriptionAndImage_When_Rendering_Then_IncludesEveryOgTag()
    {
        var share = new GetListingShareResponse(
            ListingId, "Manual POO", 50m, CanonicalUrl, OgUrl, ImageUrl, "Carte folosita un semestru.");

        var html = GetListingOgEndpoint.Render(share);

        html.Should().StartWith("<!DOCTYPE html>");
        html.Should().Contain("<title>Manual POO</title>");
        html.Should().Contain("<meta property=\"og:type\" content=\"product\" />");
        html.Should().Contain("<meta property=\"og:title\" content=\"Manual POO\" />");
        html.Should().Contain("<meta property=\"og:description\" content=\"Carte folosita un semestru.\" />");
        html.Should().Contain($"<meta property=\"og:url\" content=\"{CanonicalUrl}\" />");
        html.Should().Contain($"<meta property=\"og:image\" content=\"{ImageUrl}\" />");
        html.Should().Contain("<meta property=\"og:image:width\" content=\"1200\" />");
        html.Should().Contain("<meta property=\"og:image:height\" content=\"630\" />");
        html.Should().Contain("<meta property=\"og:price:amount\" content=\"50\" />");
        html.Should().Contain("<meta property=\"og:price:currency\" content=\"RON\" />");
        html.Should().Contain("<meta name=\"twitter:card\" content=\"summary_large_image\" />");
        html.Should().Contain("<meta name=\"twitter:title\" content=\"Manual POO\" />");
        html.Should().Contain("<meta name=\"twitter:description\" content=\"Carte folosita un semestru.\" />");
        html.Should().Contain($"<meta name=\"twitter:image\" content=\"{ImageUrl}\" />");
        html.Should().Contain($"<link rel=\"canonical\" href=\"{CanonicalUrl}\" />");
        html.Should().Contain($"<meta http-equiv=\"refresh\" content=\"0; url={CanonicalUrl}\" />");
        html.Should().Contain($"<a href=\"{CanonicalUrl}\">Manual POO</a>");
        html.Should().EndWith("</body></html>");
    }

    [Fact]
    public void Given_NullDescription_When_Rendering_Then_UsesTitleAsDescription()
    {
        var share = new GetListingShareResponse(
            ListingId, "Manual POO", 50m, CanonicalUrl, OgUrl, ImageUrl, Description: null);

        var html = GetListingOgEndpoint.Render(share);

        html.Should().Contain("<meta property=\"og:description\" content=\"Manual POO\" />");
        html.Should().Contain("<meta name=\"twitter:description\" content=\"Manual POO\" />");
    }

    [Fact]
    public void Given_NullImageUrl_When_Rendering_Then_OmitsOgImageAndTwitterImage()
    {
        var share = new GetListingShareResponse(
            ListingId, "Manual POO", 50m, CanonicalUrl, OgUrl, ImageUrl: null, Description: null);

        var html = GetListingOgEndpoint.Render(share);

        html.Should().NotContain("og:image");
        html.Should().NotContain("twitter:image");
    }

    [Fact]
    public void Given_FractionalPrice_When_Rendering_Then_FormatsWithInvariantCulture()
    {
        var share = new GetListingShareResponse(
            ListingId, "Manual POO", 99.5m, CanonicalUrl, OgUrl, ImageUrl: null, Description: null);

        var html = GetListingOgEndpoint.Render(share);

        html.Should().Contain("<meta property=\"og:price:amount\" content=\"99.5\" />");
    }

    [Fact]
    public void Given_TitleWithHtmlCharacters_When_Rendering_Then_EncodesThem()
    {
        var share = new GetListingShareResponse(
            ListingId, "Laptop <Dell> & \"Co\"", 50m, CanonicalUrl, OgUrl, ImageUrl: null, Description: null);

        var html = GetListingOgEndpoint.Render(share);

        html.Should().NotContain("<Dell>");
        html.Should().Contain("&lt;Dell&gt;");
        html.Should().Contain("&amp;");
        html.Should().Contain("&quot;Co&quot;");
    }

    [Fact]
    public void Given_DescriptionWithHtmlCharacters_When_Rendering_Then_EncodesThem()
    {
        var share = new GetListingShareResponse(
            ListingId, "Manual POO", 50m, CanonicalUrl, OgUrl, ImageUrl: null, Description: "<script>alert(1)</script>");

        var html = GetListingOgEndpoint.Render(share);

        html.Should().NotContain("<script>");
        html.Should().Contain("&lt;script&gt;alert(1)&lt;/script&gt;");
    }

    [Fact]
    public void Given_ImageUrlWithSpecialCharacters_When_Rendering_Then_EncodesThem()
    {
        const string trickyImage = "http://localhost:5173/api/v1/photos/x?y=\"&a";
        var share = new GetListingShareResponse(
            ListingId, "Manual POO", 50m, CanonicalUrl, OgUrl, trickyImage, Description: null);

        var html = GetListingOgEndpoint.Render(share);

        html.Should().Contain($"<meta property=\"og:image\" content=\"http://localhost:5173/api/v1/photos/x?y=&quot;&amp;a\" />");
    }

    [Fact]
    public void Given_CanonicalUrlWithSpecialCharacters_When_Rendering_Then_EncodesThem()
    {
        const string trickyUrl = "http://localhost:5173/listings/aa?x=\"&y";
        var share = new GetListingShareResponse(
            ListingId, "Manual POO", 50m, trickyUrl, OgUrl, ImageUrl: null, Description: null);

        var html = GetListingOgEndpoint.Render(share);

        html.Should().Contain("<meta property=\"og:url\" content=\"http://localhost:5173/listings/aa?x=&quot;&amp;y\" />");
        html.Should().Contain("<link rel=\"canonical\" href=\"http://localhost:5173/listings/aa?x=&quot;&amp;y\" />");
    }

    [Fact]
    public void Given_DraftWithoutPrice_When_Rendering_Then_OmitsPriceTags()
    {
        var share = new GetListingShareResponse(
            ListingId, "Manual POO", null, CanonicalUrl, OgUrl, ImageUrl: null, Description: null);

        var html = GetListingOgEndpoint.Render(share);

        html.Should().NotContain("og:price");
        html.Should().Contain("<meta property=\"og:title\" content=\"Manual POO\" />");
    }
}
