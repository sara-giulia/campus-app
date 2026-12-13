using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Domain.Categories;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.PickupPoints;
using CampusMarket.Api.Domain.TrainingExamples;

namespace CampusMarket.Api.Features.Listings.CreateListing;

public sealed class CreateListingHandler(
    IListingRepository repository,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider,
    ICategoryRepository categories,
    IPickupPointRepository pickupPoints,
    ITrainingExampleRepository trainingExamples)
    : ICommandHandler<CreateListingCommand, CreateListingResponse>
{
    public async Task<Result<CreateListingResponse>> HandleAsync(
        CreateListingCommand command, CancellationToken ct)
    {
        // A new listing is a draft: only the title is required here. Category, condition and price are
        // checked when they are sent and required only by PublishListing.
        // A deactivated category takes no new listings. An unknown category is not found here
        // and is refused by Listing.Create (new Listing.NewListing(Listing.CategoryInvalid)), as before.
        if (command.Category is { } categoryKey)
        {
            var category = await categories.GetByKeyAsync(categoryKey, ct);
            var categoryError = category?.CheckAcceptsListings();
            if (categoryError is not null)
                return Result<CreateListingResponse>.Failure(categoryError);
        }

        if (command.PickupPointId is { } pickupPointId)
        {
            var point = await pickupPoints.GetByIdAsync(pickupPointId, ct);
            if (point is null)
                return Result<CreateListingResponse>.Failure(PickupPoint.NotFound(pickupPointId));
            var pointError = point.CheckAcceptsListings();
            if (pointError is not null)
                return Result<CreateListingResponse>.Failure(pointError);
        }

        CustomPickup? customPickup = null;
        if (command.CustomPickup is { } customInput)
        {
            var built = CustomPickup.Create(customInput.Latitude, customInput.Longitude, customInput.Label);
            if (built.IsFailure)
                return Result<CreateListingResponse>.Failure(built.Error);
            customPickup = built.Value;
        }

        var created = Listing.Create(new Listing.NewListing(
            command.SellerId, command.Title, command.Category,
            command.Condition, command.Price, timeProvider.GetUtcNow(), command.Description,
            command.PickupPointId, customPickup));

        if (created.IsFailure)
            return Result<CreateListingResponse>.Failure(created.Error);

        var listing = created.Value;

        var added = await repository.AddAsync(listing, ct);
        if (!added)
            return Result<CreateListingResponse>.Failure(
                Error.Conflict("Listing.Duplicate", $"A listing with id '{listing.Id}' already exists."));

        // The seller picked another category than the suggested one: a training example. A missing or
        // unknown suggestion, or the suggested category itself, records nothing and never fails the request.
        var example = TrainingExample.ForCategoryChoice(
            listing, command.SuggestedCategory, command.SellerId, timeProvider.GetUtcNow());
        if (example.IsSuccess)
            trainingExamples.Add(example.Value);

        await unitOfWork.CommitAsync(ct);

        return CreateListingResponse.From(listing);
    }
}
