using CampusMarket.Api.Common.Categories;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.Photos;
using CampusMarket.Api.Features.Listings.SuggestPhotoCategory;
using CampusMarket.UnitTests.Fakes;
using Microsoft.Extensions.Options;

namespace CampusMarket.UnitTests.Features.Listings.SuggestPhotoCategory;

public class SuggestPhotoCategoryHandlerTests
{
    private static readonly byte[] PngBytes = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3, 4];
    private static readonly byte[] GifBytes = [0x47, 0x49, 0x46, 0x38, 0x39, 0x61, 0, 0, 0, 0, 0, 0];

    private static SuggestPhotoCategoryHandler BuildHandler(FakePhotoCategorySuggester suggester, double minConfidence = 0.6) =>
        new(suggester, Options.Create(new PhotoCategoryOptions { MinConfidence = minConfidence }));

    private static byte[] BuildPng(long length)
    {
        var bytes = new byte[length];
        PngBytes.AsSpan(0, 8).CopyTo(bytes);
        return bytes;
    }

    [Fact]
    public async Task Given_PngAndConfidenceAboveMinimum_When_Handling_Then_ReturnsCategoryAndConfidence()
    {
        var suggester = new FakePhotoCategorySuggester();
        var handler = BuildHandler(suggester);

        var result = await handler.HandleAsync(new SuggestPhotoCategoryQuery(PngBytes), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Category.Should().Be(Category.Electronics);
        result.Value.Confidence.Should().Be(0.87);
    }

    [Fact]
    public async Task Given_Png_When_Handling_Then_SuggesterGetsTheSameBytesOnce()
    {
        var suggester = new FakePhotoCategorySuggester();
        var handler = BuildHandler(suggester);

        await handler.HandleAsync(new SuggestPhotoCategoryQuery(PngBytes), CancellationToken.None);

        suggester.CallCount.Should().Be(1);
        suggester.LastImage.Should().BeSameAs(PngBytes);
    }

    [Fact]
    public async Task Given_ConfidenceExactlyMinimum_When_Handling_Then_KeepsCategory()
    {
        var suggester = new FakePhotoCategorySuggester { Result = new CategorySuggestion(Category.Notes, 0.6) };
        var handler = BuildHandler(suggester);

        var result = await handler.HandleAsync(new SuggestPhotoCategoryQuery(PngBytes), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Category.Should().Be(Category.Notes);
        result.Value.Confidence.Should().Be(0.6);
    }

    [Fact]
    public async Task Given_ConfidenceJustBelowMinimum_When_Handling_Then_CategoryIsNullAndConfidenceKept()
    {
        var suggester = new FakePhotoCategorySuggester { Result = new CategorySuggestion(Category.Notes, 0.59) };
        var handler = BuildHandler(suggester);

        var result = await handler.HandleAsync(new SuggestPhotoCategoryQuery(PngBytes), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Category.Should().BeNull();
        result.Value.Confidence.Should().Be(0.59);
    }

    [Fact]
    public async Task Given_MinConfidenceZeroAndConfidenceZero_When_Handling_Then_KeepsCategory()
    {
        var suggester = new FakePhotoCategorySuggester { Result = new CategorySuggestion(Category.Other, 0) };
        var handler = BuildHandler(suggester, minConfidence: 0);

        var result = await handler.HandleAsync(new SuggestPhotoCategoryQuery(PngBytes), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Category.Should().Be(Category.Other);
        result.Value.Confidence.Should().Be(0);
    }

    [Fact]
    public async Task Given_MinConfidenceOneAndConfidenceOne_When_Handling_Then_KeepsCategory()
    {
        var suggester = new FakePhotoCategorySuggester { Result = new CategorySuggestion(Category.Textbook, 1) };
        var handler = BuildHandler(suggester, minConfidence: 1);

        var result = await handler.HandleAsync(new SuggestPhotoCategoryQuery(PngBytes), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Category.Should().Be(Category.Textbook);
        result.Value.Confidence.Should().Be(1);
    }

    [Fact]
    public async Task Given_MinConfidenceOneAndConfidenceBelowOne_When_Handling_Then_CategoryIsNull()
    {
        var suggester = new FakePhotoCategorySuggester { Result = new CategorySuggestion(Category.Textbook, 0.99) };
        var handler = BuildHandler(suggester, minConfidence: 1);

        var result = await handler.HandleAsync(new SuggestPhotoCategoryQuery(PngBytes), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Category.Should().BeNull();
        result.Value.Confidence.Should().Be(0.99);
    }

    [Fact]
    public async Task Given_EmptyImage_When_Handling_Then_ReturnsEmptyAndSuggesterNotCalled()
    {
        var suggester = new FakePhotoCategorySuggester();
        var handler = BuildHandler(suggester);

        var result = await handler.HandleAsync(new SuggestPhotoCategoryQuery([]), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Photo.Empty");
        result.Error.Message.Should().Be("No file was sent.");
        suggester.CallCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_ImageOneByteOverMaxSize_When_Handling_Then_ReturnsTooLargeAndSuggesterNotCalled()
    {
        var suggester = new FakePhotoCategorySuggester();
        var handler = BuildHandler(suggester);

        var result = await handler.HandleAsync(new SuggestPhotoCategoryQuery(BuildPng(Photo.MaxSizeBytes + 1)), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Photo.TooLarge");
        result.Error.Message.Should().Be("A photo must be at most 10 MB.");
        suggester.CallCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_Gif_When_Handling_Then_ReturnsInvalidFormatAndSuggesterNotCalled()
    {
        var suggester = new FakePhotoCategorySuggester();
        var handler = BuildHandler(suggester);

        var result = await handler.HandleAsync(new SuggestPhotoCategoryQuery(GifBytes), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Photo.InvalidFormat");
        result.Error.Message.Should().Be("Only JPEG, PNG and WebP images are allowed.");
        suggester.CallCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_SuggesterUnavailable_When_Handling_Then_ReturnsUnavailable()
    {
        var suggester = new FakePhotoCategorySuggester
        {
            Result = Result<CategorySuggestion>.Failure(NoPhotoCategorySuggester.Unavailable)
        };
        var handler = BuildHandler(suggester);

        var result = await handler.HandleAsync(new SuggestPhotoCategoryQuery(PngBytes), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("PhotoCategory.Unavailable");
        result.Error.Message.Should().Be("The category cannot be suggested from a photo right now.");
        suggester.CallCount.Should().Be(1);
    }

    [Fact]
    public async Task Given_SuggesterCannotReadImage_When_Handling_Then_ReturnsInvalidFormat()
    {
        var suggester = new FakePhotoCategorySuggester
        {
            Result = Result<CategorySuggestion>.Failure(
                Error.Validation("Photo.InvalidFormat", "Only JPEG, PNG and WebP images are allowed."))
        };
        var handler = BuildHandler(suggester);

        var result = await handler.HandleAsync(new SuggestPhotoCategoryQuery(PngBytes), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Photo.InvalidFormat");
        result.Error.Message.Should().Be("Only JPEG, PNG and WebP images are allowed.");
    }
}
