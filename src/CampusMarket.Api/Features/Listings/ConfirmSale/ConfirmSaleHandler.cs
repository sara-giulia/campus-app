using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Pricing;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.Notifications;

namespace CampusMarket.Api.Features.Listings.ConfirmSale;

public sealed class ConfirmSaleHandler(
    IListingRepository repository,
    ISaleRecordRepository saleRecords,
    INotificationRepository notifications,
    IPriceSuggester suggester,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider,
    ILogger<ConfirmSaleHandler> logger)
    : ICommandHandler<ConfirmSaleCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(
        ConfirmSaleCommand command, CancellationToken ct)
    {
        var listing = await repository.GetByIdAsync(command.ListingId, ct);

        if (listing is null)
            return Result<Guid>.Failure(
                Error.NotFound("Listing.NotFound", $"Listing '{command.ListingId}' was not found."));

        if (listing.SellerId != command.RequesterId && !command.IsAdmin)
            return Result<Guid>.Failure(
                Error.Forbidden("Listing.NotOwner", "Only the seller or an Admin can confirm this sale."));

        var now = timeProvider.GetUtcNow();
        // The buyer of the confirmed sale is the member on the matching reservation.
        var reservation = listing.Reservations.FirstOrDefault(r => r.Id == command.ReservationId);
        var buyerId = reservation?.MemberId;
        var confirmed = listing.ConfirmSale(command.ReservationId, now);

        if (confirmed.IsFailure)
            return Result<Guid>.Failure(confirmed.Error);

        repository.Update(listing);
        // ConfirmSale succeeded, so the reservation exists; the sold price is the one agreed through an offer, if any.
        SaleRecording.TryRecord(listing, reservation!.PriceFor(listing), now, suggester, saleRecords, logger);

        // Notify the buyer, in the same unit of work.
        if (buyerId is not null)
        {
            var notification = Notification.Create(
                buyerId.Value,
                NotificationType.ListingSold,
                $"{listing.Title} was sold to you",
                listing.Id,
                now);
            if (notification.IsSuccess)
                notifications.Add(notification.Value);
        }

        await unitOfWork.CommitAsync(ct);

        return command.ReservationId;
    }

}
