using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Features.Listings.CreateListing;

namespace CampusMarket.UnitTests.Features.Listings.CreateListing;

// Unit tests for the shape checks of CreateListingRequest (IValidatable). They only cover the
// request shape (title not blank, title/description max lengths, price ≥ 0 when present);
// the business rules of Listing.Create (new Listing.NewListing(required Category/Condition/Price on publish, price upper bound))
// are tested by the handler and domain tests.
public class CreateListingRequestValidateTests
{
    private static CreateListingRequest Request(
        string title = "Manual POO",
        decimal? price = 50m,
        string? description = null) =>
        new(title, Category.Textbook, Condition.Good, price, description);

    [Fact]
    public void Given_ValidRequest_When_Validating_Then_NoErrors()
    {
        var errors = Request().Validate();

        errors.Should().BeEmpty();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\t")]
    public void Given_BlankTitle_When_Validating_Then_TitleError(string title)
    {
        var errors = Request(title: title).Validate();

        errors.Should().ContainKey("title");
        errors["title"].Should().Contain(e => e.Contains("required", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Given_TitleAtMaxLength_When_Validating_Then_NoTitleError()
    {
        var title = new string('a', Listing.MaxTitleLength);

        var errors = Request(title: title).Validate();

        errors.Should().NotContainKey("title");
    }

    [Fact]
    public void Given_TitleOverMaxLength_When_Validating_Then_TitleError()
    {
        var title = new string('a', Listing.MaxTitleLength + 1);

        var errors = Request(title: title).Validate();

        errors.Should().ContainKey("title");
        errors["title"].Should().Contain(e => e.Contains(Listing.MaxTitleLength.ToString()));
    }

    [Fact]
    public void Given_DescriptionAtMaxLength_When_Validating_Then_NoDescriptionError()
    {
        var description = new string('a', Listing.MaxDescriptionLength);

        var errors = Request(description: description).Validate();

        errors.Should().NotContainKey("description");
    }

    [Fact]
    public void Given_DescriptionOverMaxLength_When_Validating_Then_DescriptionError()
    {
        var description = new string('a', Listing.MaxDescriptionLength + 1);

        var errors = Request(description: description).Validate();

        errors.Should().ContainKey("description");
        errors["description"].Should().Contain(e => e.Contains(Listing.MaxDescriptionLength.ToString()));
    }

    [Fact]
    public void Given_NegativePrice_When_Validating_Then_PriceError()
    {
        var errors = Request(price: -1m).Validate();

        errors.Should().ContainKey("price");
    }

    [Fact]
    public void Given_ZeroPrice_When_Validating_Then_NoPriceError()
    {
        // Price of 0 is accepted here (a "give-away" draft); Money.Create puts an upper bound of its own.
        var errors = Request(price: 0m).Validate();

        errors.Should().NotContainKey("price");
    }

    [Fact]
    public void Given_NullPrice_When_Validating_Then_NoPriceError()
    {
        // A draft may be saved without a price; Listing.Publish requires one later.
        var errors = Request(price: null).Validate();

        errors.Should().NotContainKey("price");
    }

    [Fact]
    public void Given_MultipleProblems_When_Validating_Then_AllAreReported()
    {
        var request = Request(
            title: "",
            price: -5m,
            description: new string('a', Listing.MaxDescriptionLength + 1));

        var errors = request.Validate();

        errors.Should().ContainKeys("title", "price", "description");
    }
}
