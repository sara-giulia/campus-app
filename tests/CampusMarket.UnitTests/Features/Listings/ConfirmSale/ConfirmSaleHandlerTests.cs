using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.Notifications;
using CampusMarket.Api.Features.Listings.ConfirmSale;
using CampusMarket.UnitTests.Fakes;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace CampusMarket.UnitTests.Features.Listings.ConfirmSale;

public class ConfirmSaleHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid SellerId = new("11111111-1111-1111-1111-111111111111");
    private static readonly Guid BuyerId = new("22222222-2222-2222-2222-222222222222");
    private static readonly Guid OtherMemberId = new("33333333-3333-3333-3333-333333333333");
    private static readonly Guid AdminId = new("44444444-4444-4444-4444-444444444444");

    private static (Listing Listing, Reservation Reservation) BuildReservedListing()
    {
        var listing = Listing.Create(new Listing.NewListing(SellerId, "Algebra book", Category.Textbook, Condition.Good, 25m, Now)).Value;
        listing.Publish(Now.AddDays(30));
        var reservation = listing.Reserve(BuyerId, Now).Value;
        return (listing, reservation);
    }

    [Fact]
    public async Task Given_ReservedListing_When_SellerConfirms_Then_ListingSoldAndSavesOnce()
    {
        var (listing, reservation) = BuildReservedListing();
        var repository = new FakeListingRepository();
        repository.Items[listing.Id] = listing;
        var unitOfWork = new FakeUnitOfWork();
        var handler = new ConfirmSaleHandler(repository, new FakeSaleRecordRepository(), new FakeNotificationRepository(), new FakePriceSuggester(), unitOfWork, new FixedTimeProvider(Now.AddHours(1)), NullLogger<ConfirmSaleHandler>.Instance);
        var command = new ConfirmSaleCommand(listing.Id, reservation.Id, SellerId, false);

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(reservation.Id);
        listing.Status.Should().Be(ListingStatus.Sold);
        reservation.Status.Should().Be(ReservationStatus.Completed);
        unitOfWork.SaveCount.Should().Be(1);
        repository.UpdateCount.Should().Be(1);
    }

    [Fact]
    public async Task Given_ReservedListing_When_AdminConfirms_Then_ListingSoldAndSavesOnce()
    {
        var (listing, reservation) = BuildReservedListing();
        var repository = new FakeListingRepository();
        repository.Items[listing.Id] = listing;
        var unitOfWork = new FakeUnitOfWork();
        var handler = new ConfirmSaleHandler(repository, new FakeSaleRecordRepository(), new FakeNotificationRepository(), new FakePriceSuggester(), unitOfWork, new FixedTimeProvider(Now.AddHours(1)), NullLogger<ConfirmSaleHandler>.Instance);
        var command = new ConfirmSaleCommand(listing.Id, reservation.Id, AdminId, true);

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(reservation.Id);
        listing.Status.Should().Be(ListingStatus.Sold);
        reservation.Status.Should().Be(ReservationStatus.Completed);
        unitOfWork.SaveCount.Should().Be(1);
        repository.UpdateCount.Should().Be(1);
    }

    [Fact]
    public async Task Given_ReservedListing_When_BuyerConfirms_Then_ReturnsForbiddenAndDoesNotSave()
    {
        var (listing, reservation) = BuildReservedListing();
        var repository = new FakeListingRepository();
        repository.Items[listing.Id] = listing;
        var unitOfWork = new FakeUnitOfWork();
        var handler = new ConfirmSaleHandler(repository, new FakeSaleRecordRepository(), new FakeNotificationRepository(), new FakePriceSuggester(), unitOfWork, new FixedTimeProvider(Now.AddHours(1)), NullLogger<ConfirmSaleHandler>.Instance);
        var command = new ConfirmSaleCommand(listing.Id, reservation.Id, BuyerId, false);
        var statusBefore = listing.Status;
        var versionBefore = listing.Version;

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        result.Error.Code.Should().Be("Listing.NotOwner");
        result.Error.Message.Should().Be("Only the seller or an Admin can confirm this sale.");
        listing.Status.Should().Be(statusBefore);
        listing.Version.Should().Be(versionBefore);
        reservation.Status.Should().Be(ReservationStatus.Active);
        unitOfWork.SaveCount.Should().Be(0);
        repository.UpdateCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_ReservedListing_When_OtherMemberConfirms_Then_ReturnsForbiddenAndDoesNotSave()
    {
        var (listing, reservation) = BuildReservedListing();
        var repository = new FakeListingRepository();
        repository.Items[listing.Id] = listing;
        var unitOfWork = new FakeUnitOfWork();
        var handler = new ConfirmSaleHandler(repository, new FakeSaleRecordRepository(), new FakeNotificationRepository(), new FakePriceSuggester(), unitOfWork, new FixedTimeProvider(Now.AddHours(1)), NullLogger<ConfirmSaleHandler>.Instance);
        var command = new ConfirmSaleCommand(listing.Id, reservation.Id, OtherMemberId, false);
        var statusBefore = listing.Status;
        var versionBefore = listing.Version;

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        result.Error.Code.Should().Be("Listing.NotOwner");
        result.Error.Message.Should().Be("Only the seller or an Admin can confirm this sale.");
        listing.Status.Should().Be(statusBefore);
        listing.Version.Should().Be(versionBefore);
        reservation.Status.Should().Be(ReservationStatus.Active);
        unitOfWork.SaveCount.Should().Be(0);
        repository.UpdateCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_UnknownListing_When_SellerConfirms_Then_ReturnsNotFoundAndDoesNotSave()
    {
        var repository = new FakeListingRepository();
        var unitOfWork = new FakeUnitOfWork();
        var handler = new ConfirmSaleHandler(repository, new FakeSaleRecordRepository(), new FakeNotificationRepository(), new FakePriceSuggester(), unitOfWork, new FixedTimeProvider(Now.AddHours(1)), NullLogger<ConfirmSaleHandler>.Instance);
        var unknownListingId = Guid.NewGuid();
        var command = new ConfirmSaleCommand(unknownListingId, Guid.NewGuid(), SellerId, false);

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.NotFound);
        result.Error.Code.Should().Be("Listing.NotFound");
        result.Error.Message.Should().Be($"Listing '{unknownListingId}' was not found.");
        unitOfWork.SaveCount.Should().Be(0);
        repository.UpdateCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_UnknownListing_When_OtherMemberConfirms_Then_ReturnsNotFoundNotForbidden()
    {
        var repository = new FakeListingRepository();
        var unitOfWork = new FakeUnitOfWork();
        var handler = new ConfirmSaleHandler(repository, new FakeSaleRecordRepository(), new FakeNotificationRepository(), new FakePriceSuggester(), unitOfWork, new FixedTimeProvider(Now.AddHours(1)), NullLogger<ConfirmSaleHandler>.Instance);
        var unknownListingId = Guid.NewGuid();
        var command = new ConfirmSaleCommand(unknownListingId, Guid.NewGuid(), OtherMemberId, false);

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.NotFound);
        result.Error.Code.Should().Be("Listing.NotFound");
        result.Error.Message.Should().Be($"Listing '{unknownListingId}' was not found.");
        unitOfWork.SaveCount.Should().Be(0);
        repository.UpdateCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_ReservedListing_When_SellerConfirmsUnknownReservationId_Then_ReturnsReservationNotFoundAndDoesNotSave()
    {
        var (listing, _) = BuildReservedListing();
        var repository = new FakeListingRepository();
        repository.Items[listing.Id] = listing;
        var unitOfWork = new FakeUnitOfWork();
        var handler = new ConfirmSaleHandler(repository, new FakeSaleRecordRepository(), new FakeNotificationRepository(), new FakePriceSuggester(), unitOfWork, new FixedTimeProvider(Now.AddHours(1)), NullLogger<ConfirmSaleHandler>.Instance);
        var command = new ConfirmSaleCommand(listing.Id, Guid.NewGuid(), SellerId, false);
        var statusBefore = listing.Status;
        var versionBefore = listing.Version;

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.NotFound);
        result.Error.Code.Should().Be("Reservation.NotFound");
        result.Error.Message.Should().Be("Reservation not found.");
        listing.Status.Should().Be(statusBefore);
        listing.Version.Should().Be(versionBefore);
        unitOfWork.SaveCount.Should().Be(0);
        repository.UpdateCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_ReservedListing_When_BuyerConfirmsUnknownReservationId_Then_ReturnsForbiddenBeforeReservationCheck()
    {
        var (listing, _) = BuildReservedListing();
        var repository = new FakeListingRepository();
        repository.Items[listing.Id] = listing;
        var unitOfWork = new FakeUnitOfWork();
        var handler = new ConfirmSaleHandler(repository, new FakeSaleRecordRepository(), new FakeNotificationRepository(), new FakePriceSuggester(), unitOfWork, new FixedTimeProvider(Now.AddHours(1)), NullLogger<ConfirmSaleHandler>.Instance);
        var command = new ConfirmSaleCommand(listing.Id, Guid.NewGuid(), BuyerId, false);
        var statusBefore = listing.Status;
        var versionBefore = listing.Version;

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        result.Error.Code.Should().Be("Listing.NotOwner");
        result.Error.Message.Should().Be("Only the seller or an Admin can confirm this sale.");
        listing.Status.Should().Be(statusBefore);
        listing.Version.Should().Be(versionBefore);
        unitOfWork.SaveCount.Should().Be(0);
        repository.UpdateCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_ReservedListing_When_SellerConfirmsAtExactExpiry_Then_ReturnsReservationExpiredAndDoesNotSave()
    {
        var (listing, reservation) = BuildReservedListing();
        var repository = new FakeListingRepository();
        repository.Items[listing.Id] = listing;
        var unitOfWork = new FakeUnitOfWork();
        var handler = new ConfirmSaleHandler(repository, new FakeSaleRecordRepository(), new FakeNotificationRepository(), new FakePriceSuggester(), unitOfWork, new FixedTimeProvider(Now.AddHours(48)), NullLogger<ConfirmSaleHandler>.Instance);
        var command = new ConfirmSaleCommand(listing.Id, reservation.Id, SellerId, false);
        var statusBefore = listing.Status;
        var versionBefore = listing.Version;

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Reservation.Expired");
        result.Error.Message.Should().Be("The reservation has expired.");
        listing.Status.Should().Be(statusBefore);
        listing.Version.Should().Be(versionBefore);
        reservation.Status.Should().Be(ReservationStatus.Active);
        unitOfWork.SaveCount.Should().Be(0);
        repository.UpdateCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_SuggesterReturns120_When_SellerConfirms_Then_SavesOneSaleRecord()
    {
        var (listing, reservation) = BuildReservedListing();
        var repository = new FakeListingRepository();
        repository.Items[listing.Id] = listing;
        var unitOfWork = new FakeUnitOfWork();
        var saleRecords = new FakeSaleRecordRepository();
        var suggester = new FakePriceSuggester { SuggestedPrice = 120 };
        var handler = new ConfirmSaleHandler(repository, saleRecords, new FakeNotificationRepository(), suggester, unitOfWork, new FixedTimeProvider(Now.AddHours(1)), NullLogger<ConfirmSaleHandler>.Instance);
        var command = new ConfirmSaleCommand(listing.Id, reservation.Id, SellerId, false);

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        listing.Status.Should().Be(ListingStatus.Sold);
        unitOfWork.SaveCount.Should().Be(1);
        saleRecords.Items.Should().HaveCount(1);
        saleRecords.Items[0].ListingId.Should().Be(listing.Id);
        saleRecords.Items[0].Category.Should().Be(Category.Textbook);
        saleRecords.Items[0].Condition.Should().Be(Condition.Good);
        saleRecords.Items[0].SuggestedPrice.Should().Be(120m);
        saleRecords.Items[0].SoldPrice.Should().Be(25m);
        saleRecords.Items[0].SoldAt.Should().Be(Now.AddHours(1));
        suggester.LastTitle.Should().Be("Algebra book");
        suggester.LastCategory.Should().Be(Category.Textbook);
        suggester.LastCondition.Should().Be(Condition.Good);
    }

    [Fact]
    public async Task Given_SuggesterThrows_When_SellerConfirms_Then_SaleSucceedsWithoutRecord()
    {
        var (listing, reservation) = BuildReservedListing();
        var repository = new FakeListingRepository();
        repository.Items[listing.Id] = listing;
        var unitOfWork = new FakeUnitOfWork();
        var saleRecords = new FakeSaleRecordRepository();
        var suggester = new FakePriceSuggester { ThrowOnSuggest = true };
        var handler = new ConfirmSaleHandler(repository, saleRecords, new FakeNotificationRepository(), suggester, unitOfWork, new FixedTimeProvider(Now.AddHours(1)), NullLogger<ConfirmSaleHandler>.Instance);
        var command = new ConfirmSaleCommand(listing.Id, reservation.Id, SellerId, false);

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        listing.Status.Should().Be(ListingStatus.Sold);
        unitOfWork.SaveCount.Should().Be(1);
        saleRecords.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_SuggesterReturnsZero_When_SellerConfirms_Then_SaleSucceedsWithoutRecord()
    {
        var (listing, reservation) = BuildReservedListing();
        var repository = new FakeListingRepository();
        repository.Items[listing.Id] = listing;
        var unitOfWork = new FakeUnitOfWork();
        var saleRecords = new FakeSaleRecordRepository();
        var suggester = new FakePriceSuggester { SuggestedPrice = 0 };
        var handler = new ConfirmSaleHandler(repository, saleRecords, new FakeNotificationRepository(), suggester, unitOfWork, new FixedTimeProvider(Now.AddHours(1)), NullLogger<ConfirmSaleHandler>.Instance);
        var command = new ConfirmSaleCommand(listing.Id, reservation.Id, SellerId, false);

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        listing.Status.Should().Be(ListingStatus.Sold);
        unitOfWork.SaveCount.Should().Be(1);
        saleRecords.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_BuyerConfirms_When_Confirming_Then_NoSaleRecordSaved()
    {
        var (listing, reservation) = BuildReservedListing();
        var repository = new FakeListingRepository();
        repository.Items[listing.Id] = listing;
        var unitOfWork = new FakeUnitOfWork();
        var saleRecords = new FakeSaleRecordRepository();
        var suggester = new FakePriceSuggester { SuggestedPrice = 120 };
        var handler = new ConfirmSaleHandler(repository, saleRecords, new FakeNotificationRepository(), suggester, unitOfWork, new FixedTimeProvider(Now.AddHours(1)), NullLogger<ConfirmSaleHandler>.Instance);
        var command = new ConfirmSaleCommand(listing.Id, reservation.Id, BuyerId, false);

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        saleRecords.Items.Should().BeEmpty();
        suggester.CallCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_SuggesterThrows_When_SellerConfirms_Then_LogsOneWarning()
    {
        var (listing, reservation) = BuildReservedListing();
        var repository = new FakeListingRepository();
        repository.Items[listing.Id] = listing;
        var suggester = new FakePriceSuggester { ThrowOnSuggest = true };
        var logger = new FakeLogger<ConfirmSaleHandler>();
        var handler = new ConfirmSaleHandler(repository, new FakeSaleRecordRepository(), new FakeNotificationRepository(), suggester, new FakeUnitOfWork(), new FixedTimeProvider(Now.AddHours(1)), logger);
        var command = new ConfirmSaleCommand(listing.Id, reservation.Id, SellerId, false);

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        logger.Entries.Should().Equal(new FakeLogger<ConfirmSaleHandler>.LogEntry(
            LogLevel.Warning,
            "Price suggester threw while recording a sale; no SaleRecord saved for this confirmation."));
    }

    [Fact]
    public async Task Given_SuggesterReturnsZero_When_SellerConfirms_Then_LogsOneWarningWithListingId()
    {
        var (listing, reservation) = BuildReservedListing();
        var repository = new FakeListingRepository();
        repository.Items[listing.Id] = listing;
        var suggester = new FakePriceSuggester { SuggestedPrice = 0 };
        var logger = new FakeLogger<ConfirmSaleHandler>();
        var handler = new ConfirmSaleHandler(repository, new FakeSaleRecordRepository(), new FakeNotificationRepository(), suggester, new FakeUnitOfWork(), new FixedTimeProvider(Now.AddHours(1)), logger);
        var command = new ConfirmSaleCommand(listing.Id, reservation.Id, SellerId, false);

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        logger.Entries.Should().Equal(new FakeLogger<ConfirmSaleHandler>.LogEntry(
            LogLevel.Warning,
            $"Price suggester returned no usable suggestion (<= 0) for listing {listing.Id}; no SaleRecord saved."));
    }

    [Fact]
    public async Task Given_SuggesterReturnsPositivePrice_When_SellerConfirms_Then_LogsNothing()
    {
        var (listing, reservation) = BuildReservedListing();
        var repository = new FakeListingRepository();
        repository.Items[listing.Id] = listing;
        var suggester = new FakePriceSuggester { SuggestedPrice = 120 };
        var logger = new FakeLogger<ConfirmSaleHandler>();
        var handler = new ConfirmSaleHandler(repository, new FakeSaleRecordRepository(), new FakeNotificationRepository(), suggester, new FakeUnitOfWork(), new FixedTimeProvider(Now.AddHours(1)), logger);
        var command = new ConfirmSaleCommand(listing.Id, reservation.Id, SellerId, false);

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        logger.Entries.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_ReservedListing_When_SellerConfirms_Then_NotifiesBuyerOnce()
    {
        var (listing, reservation) = BuildReservedListing();
        var repository = new FakeListingRepository();
        repository.Items[listing.Id] = listing;
        var notifications = new FakeNotificationRepository();
        var unitOfWork = new FakeUnitOfWork();
        var handler = new ConfirmSaleHandler(repository, new FakeSaleRecordRepository(), notifications, new FakePriceSuggester(), unitOfWork, new FixedTimeProvider(Now.AddHours(1)), NullLogger<ConfirmSaleHandler>.Instance);
        var command = new ConfirmSaleCommand(listing.Id, reservation.Id, SellerId, false);

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        notifications.Items.Should().ContainSingle();
        notifications.Items[0].MemberId.Should().Be(BuyerId);
        notifications.Items[0].Type.Should().Be(NotificationType.ListingSold);
        notifications.Items[0].Message.Should().Be("Algebra book was sold to you");
        notifications.Items[0].ListingId.Should().Be(listing.Id);
        notifications.Items[0].CreatedAt.Should().Be(Now.AddHours(1));
        notifications.Items[0].ReadAt.Should().BeNull();
    }

    [Fact]
    public async Task Given_AnotherMember_When_Confirming_Then_DoesNotNotify()
    {
        var (listing, reservation) = BuildReservedListing();
        var repository = new FakeListingRepository();
        repository.Items[listing.Id] = listing;
        var notifications = new FakeNotificationRepository();
        var unitOfWork = new FakeUnitOfWork();
        var handler = new ConfirmSaleHandler(repository, new FakeSaleRecordRepository(), notifications, new FakePriceSuggester(), unitOfWork, new FixedTimeProvider(Now.AddHours(1)), NullLogger<ConfirmSaleHandler>.Instance);
        var command = new ConfirmSaleCommand(listing.Id, reservation.Id, OtherMemberId, false);

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        result.Error.Code.Should().Be("Listing.NotOwner");
        result.Error.Message.Should().Be("Only the seller or an Admin can confirm this sale.");
        notifications.Items.Should().BeEmpty();
        unitOfWork.SaveCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_ExpiredReservation_When_SellerConfirms_Then_DoesNotNotify()
    {
        var (listing, reservation) = BuildReservedListing();
        var repository = new FakeListingRepository();
        repository.Items[listing.Id] = listing;
        var notifications = new FakeNotificationRepository();
        var unitOfWork = new FakeUnitOfWork();
        var handler = new ConfirmSaleHandler(repository, new FakeSaleRecordRepository(), notifications, new FakePriceSuggester(), unitOfWork, new FixedTimeProvider(Now.AddHours(48)), NullLogger<ConfirmSaleHandler>.Instance);
        var command = new ConfirmSaleCommand(listing.Id, reservation.Id, SellerId, false);

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Reservation.Expired");
        result.Error.Message.Should().Be("The reservation has expired.");
        notifications.Items.Should().BeEmpty();
        unitOfWork.SaveCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_ReservationWithAgreedPrice_When_SellerConfirms_Then_SaleRecordHasAgreedPrice()
    {
        var listing = Listing.Create(new Listing.NewListing(SellerId, "Algebra book", Category.Textbook, Condition.Good, 100m, Now)).Value;
        listing.Publish(Now.AddDays(30));
        var reservation = listing.Reserve(BuyerId, Now, Money.Create(80m).Value).Value;
        var repository = new FakeListingRepository();
        repository.Items[listing.Id] = listing;
        var saleRecords = new FakeSaleRecordRepository();
        var handler = new ConfirmSaleHandler(repository, saleRecords, new FakeNotificationRepository(), new FakePriceSuggester(), new FakeUnitOfWork(), new FixedTimeProvider(Now.AddHours(1)), NullLogger<ConfirmSaleHandler>.Instance);
        var command = new ConfirmSaleCommand(listing.Id, reservation.Id, SellerId, false);

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        listing.Status.Should().Be(ListingStatus.Sold);
        saleRecords.Items.Should().ContainSingle();
        saleRecords.Items[0].SoldPrice.Should().Be(80m);
    }

    [Fact]
    public async Task Given_ReservationWithoutAgreedPrice_When_SellerConfirms_Then_SaleRecordHasListingPrice()
    {
        var listing = Listing.Create(new Listing.NewListing(SellerId, "Algebra book", Category.Textbook, Condition.Good, 100m, Now)).Value;
        listing.Publish(Now.AddDays(30));
        var reservation = listing.Reserve(BuyerId, Now).Value;
        var repository = new FakeListingRepository();
        repository.Items[listing.Id] = listing;
        var saleRecords = new FakeSaleRecordRepository();
        var handler = new ConfirmSaleHandler(repository, saleRecords, new FakeNotificationRepository(), new FakePriceSuggester(), new FakeUnitOfWork(), new FixedTimeProvider(Now.AddHours(1)), NullLogger<ConfirmSaleHandler>.Instance);
        var command = new ConfirmSaleCommand(listing.Id, reservation.Id, SellerId, false);

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        saleRecords.Items.Should().ContainSingle();
        saleRecords.Items[0].SoldPrice.Should().Be(100m);
    }
}
