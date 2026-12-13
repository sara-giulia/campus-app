using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Domain.Categories;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.PickupPoints;
using CampusMarket.Api.Domain.TrainingExamples;

namespace CampusMarket.Api.Features.Listings.UpdateListing;

public sealed class UpdateListingHandler(
    IListingRepository repository,
    IUnitOfWork unitOfWork,
    ICategoryRepository categories,
    IPickupPointRepository pickupPoints,
    ITrainingExampleRepository trainingExamples,
    TimeProvider timeProvider)
    : ICommandHandler<UpdateListingCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(
        UpdateListingCommand command, CancellationToken ct)
    {
        var listing = await repository.GetByIdAsync(command.Id, ct);

        if (listing is null)
            return Result<Guid>.Failure(
                Error.NotFound("Listing.NotFound", $"Listing '{command.Id}' was not found."));

        if (listing.SellerId != command.RequesterId && !command.IsAdmin)
            return Result<Guid>.Failure(
                Error.Forbidden("Listing.NotOwner", "Only the seller or an Admin can change this listing."));

        // A draft may leave category, condition and price empty; Listing.UpdateDetails refuses to clear
        // them on a listing that is not a draft (Listing.CategoryRequired / ConditionRequired / PriceRequired).
        // Only moving the listing into a deactivated category is refused: a listing that is already
        // in a deactivated category can still be edited while it stays there.
        if (command.Category is { } categoryKey && categoryKey != listing.Category)
        {
            var category = await categories.GetByKeyAsync(categoryKey, ct);
            var categoryError = category?.CheckAcceptsListings();
            if (categoryError is not null)
                return Result<Guid>.Failure(categoryError);
        }

        // Moving the listing to a new pickup point must land on an active one; keeping the
        // existing (even deactivated) point is allowed, matching the category rule above.
        if (command.PickupPointId is { } pickupPointId && pickupPointId != listing.PickupPointId)
        {
            var point = await pickupPoints.GetByIdAsync(pickupPointId, ct);
            if (point is null)
                return Result<Guid>.Failure(PickupPoint.NotFound(pickupPointId));
            var pointError = point.CheckAcceptsListings();
            if (pointError is not null)
                return Result<Guid>.Failure(pointError);
        }

        CustomPickup? customPickup = null;
        if (command.CustomPickup is { } customInput)
        {
            var built = CustomPickup.Create(customInput.Latitude, customInput.Longitude, customInput.Label);
            if (built.IsFailure)
                return Result<Guid>.Failure(built.Error);
            customPickup = built.Value;
        }

        var updated = listing.UpdateDetails(new Listing.ListingEdits(
            command.Title, command.Category, command.Condition, command.Price, command.Description,
            command.PickupPointId, customPickup));

        if (updated.IsFailure)
            return Result<Guid>.Failure(updated.Error);

        await RecordCategoryChoiceAsync(listing, command, ct);

        repository.Update(listing);
        await unitOfWork.CommitAsync(ct);

        return listing.Id;
    }

    // Only the seller's own choice counts (an Admin editing the listing is not a seller choice).
    // One example per listing: a later edit relabels it. A missing or unknown suggestion, or the
    // suggested category itself, records nothing and never fails the request.
    private async Task RecordCategoryChoiceAsync(Listing listing, UpdateListingCommand command, CancellationToken ct)
    {
        if (command.RequesterId != listing.SellerId)
            return;

        var now = timeProvider.GetUtcNow();
        var existing = await trainingExamples.GetAsync(listing.Id, TrainingExampleKind.Category, ct);
        if (existing is not null)
        {
            existing.RelabelCategory(listing, command.SuggestedCategory, command.RequesterId, now);
            return;
        }

        var created = TrainingExample.ForCategoryChoice(listing, command.SuggestedCategory, command.RequesterId, now);
        if (created.IsSuccess)
            trainingExamples.Add(created.Value);
    }
}
