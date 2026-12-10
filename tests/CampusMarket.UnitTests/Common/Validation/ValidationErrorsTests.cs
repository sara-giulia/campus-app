using CampusMarket.Api.Common.Validation;

namespace CampusMarket.UnitTests.Common.Validation;

public class ValidationErrorsTests
{
    private static readonly string[] TwoTitleMessages = ["Title is required.", "Title is too long."];
    private static readonly string[] FirstTitleMessage = ["Title is required."];

    [Theory]
    [InlineData("Title", "title")]
    [InlineData("MinPrice", "minPrice")]
    [InlineData("title", "title")]
    public void Given_FieldName_When_Adding_Then_KeyIsCamelCase(string field, string expectedKey)
    {
        var errors = new ValidationErrors();

        errors.Add(field, "Invalid.");

        errors.ToDictionary().Should().ContainSingle().Which.Key.Should().Be(expectedKey);
    }

    [Fact]
    public void Given_OneError_When_Adding_Then_DictionaryHasTheMessage()
    {
        var errors = new ValidationErrors();

        errors.Add("Title", "Title is required.");

        errors.ToDictionary()["title"].Should().Equal(FirstTitleMessage);
    }

    [Fact]
    public void Given_TwoMessagesForSameField_When_Adding_Then_TheyAccumulateInOrder()
    {
        var errors = new ValidationErrors();
        errors.Add("Title", "Title is required.");

        errors.Add("title", "Title is too long.");

        var dictionary = errors.ToDictionary();
        dictionary.Should().ContainSingle();
        dictionary["title"].Should().Equal(TwoTitleMessages);
    }

    [Fact]
    public void Given_NoErrorAdded_When_CheckingHasErrors_Then_ReturnsFalse()
    {
        var errors = new ValidationErrors();

        var hasErrors = errors.HasErrors;

        hasErrors.Should().BeFalse();
        errors.ToDictionary().Should().BeEmpty();
    }

    [Fact]
    public void Given_OneErrorAdded_When_CheckingHasErrors_Then_ReturnsTrue()
    {
        var errors = new ValidationErrors();
        errors.Add("Price", "Price must be positive.");

        var hasErrors = errors.HasErrors;

        hasErrors.Should().BeTrue();
    }

    [Fact]
    public void Given_DictionaryTaken_When_AddingMoreErrors_Then_TheCopyDoesNotChange()
    {
        var errors = new ValidationErrors();
        errors.Add("Title", "Title is required.");
        var copy = errors.ToDictionary();

        errors.Add("Title", "Title is too long.");
        errors.Add("Price", "Price must be positive.");

        copy.Should().ContainSingle();
        copy["title"].Should().Equal(FirstTitleMessage);
    }

    [Fact]
    public void Given_DictionaryTaken_When_ChangingTheCopy_Then_TheErrorsDoNotChange()
    {
        var errors = new ValidationErrors();
        errors.Add("Title", "Title is required.");
        var copy = errors.ToDictionary();

        copy.Remove("title");

        errors.ToDictionary()["title"].Should().Equal(FirstTitleMessage);
    }

    [Fact]
    public void Given_NullFieldName_When_Adding_Then_ThrowsArgumentNullException()
    {
        var errors = new ValidationErrors();

        Action act = () => errors.Add(null!, "Invalid.");

        act.Should().Throw<ArgumentNullException>().WithParameterName("field");
        errors.HasErrors.Should().BeFalse();
    }

    [Fact]
    public void Given_EmptyFieldName_When_Adding_Then_ThrowsArgumentException()
    {
        var errors = new ValidationErrors();

        Action act = () => errors.Add("", "Invalid.");

        act.Should().Throw<ArgumentException>().WithParameterName("field");
        errors.HasErrors.Should().BeFalse();
    }
}
