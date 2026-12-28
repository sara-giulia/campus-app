using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Pickup;
using CampusMarket.Api.Common.Pricing;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.Notifications;

namespace CampusMarket.Api.Features.Listings.ConfirmPickup;

// Verifies the scanned QR token, checks that the caller is the buyer on that reservation, then confirms
// the sale and records the SaleRecord — the same post-confirm bookkeeping ConfirmSaleHandler does for
// the seller-driven path. The buyer-driven confirmation is a shortcut for the physical handoff; it goes
// through the same domain method (Listing.ConfirmSale) so the two paths stay in sync.
public sealed class ConfirmPickupHandler(
    IListingRepository repository,
    ISaleRecordRepository saleRecords,
    INotificationRepository notifications,
    IPickupTokenService tokens,
    IPriceSuggester suggester,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider,
    ILogger<ConfirmPickupHandler> logger)
    : ICommandHandler<ConfirmPickupCommand, ConfirmPickupResponse>
{
    public async Task<Result<ConfirmPickupResponse>> HandleAsync(
        ConfirmPickupCommand command, CancellationToken ct)
    {
        var now = timeProvider.GetUtcNow();
        var verification = tokens.Verify(command.Token, now);
        if (!verification.IsValid)
            return Result<ConfirmPickupResponse>.Failure(
                Error.Validation(verification.FailureCode!, "The pickup QR is not valid or has expired."));

        var listing = await repository.GetByIdAsync(verification.ListingId!.Value, ct);
        if (listing is null)
            return Result<ConfirmPickupResponse>.Failure(
                Error.NotFound("Listing.NotFound", $"Listing '{verification.ListingId}' was not found."));

        var reservation = listing.Reservations.FirstOrDefault(r => r.Id == verification.ReservationId!.Value);
        if (reservation is null)
            return Result<ConfirmPickupResponse>.Failure(
                Error.NotFound("Reservation.NotFound", $"Reservation '{verification.ReservationId}' was not found on this listing."));

        if (reservation.MemberId != command.RequesterId)
            return Result<ConfirmPickupResponse>.Failure(
                Error.Forbidden("Pickup.NotBuyer", "Only the buyer named on the reservation can confirm the pickup."));

        var confirmed = listing.ConfirmSale(reservation.Id, now);
        if (confirmed.IsFailure)
            return Result<ConfirmPickupResponse>.Failure(confirmed.Error);

        repository.Update(listing);
        SaleRecording.TryRecord(listing, reservation.PriceFor(listing), now, suggester, saleRecords, logger);

        // Notify the seller, mirroring the buyer notification ConfirmSaleHandler sends to the buyer.
        var notification = Notification.Create(
            listing.SellerId,
            NotificationType.ListingSold,
            $"{listing.Title} was picked up by the buyer",
            listing.Id,
            now);
        if (notification.IsSuccess)
            notifications.Add(notification.Value);

        await unitOfWork.CommitAsync(ct);

        return new ConfirmPickupResponse(listing.Id, listing.Title);
    }

}
