using CampusMarket.Api.Common.Categories;
using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.Photos;
using CampusMarket.Api.Features.Listings.SuggestCategory;
using Microsoft.Extensions.Options;

namespace CampusMarket.Api.Features.Listings.SuggestPhotoCategory;

// Pure query: no state changes, no IUnitOfWork, the photo is not stored. The file is checked with the same rules
// as an upload (Photo.CheckImage). The answer has the shape of the text suggestion: below the minimum confidence
// (Ml:PhotoCategory:MinConfidence, chosen on the dev photos) the category is null, only the confidence is sent.
public sealed class SuggestPhotoCategoryHandler(IPhotoCategorySuggester suggester, IOptions<PhotoCategoryOptions> options)
    : IQueryHandler<SuggestPhotoCategoryQuery, SuggestCategoryResponse>
{
    public Task<Result<SuggestCategoryResponse>> HandleAsync(SuggestPhotoCategoryQuery query, CancellationToken ct)
    {
        var imageError = Photo.CheckImage(query.Image);
        if (imageError is not null)
            return Task.FromResult(Result<SuggestCategoryResponse>.Failure(imageError));

        var suggestion = suggester.Suggest(query.Image);
        if (suggestion.IsFailure)
            return Task.FromResult(Result<SuggestCategoryResponse>.Failure(suggestion.Error));

        var confidence = suggestion.Value.Confidence;
        var category = confidence >= options.Value.MinConfidence ? suggestion.Value.Category : (Category?)null;
        return Task.FromResult<Result<SuggestCategoryResponse>>(new SuggestCategoryResponse(category, confidence));
    }
}
