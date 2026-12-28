using CampusMarket.Api.Common.Pickup;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.Notifications;
using CampusMarket.Api.Features.Listings.ConfirmPickup;
using CampusMarket.UnitTests.Fakes;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace CampusMarket.UnitTests.Features.Listings.ConfirmPickup;

public class ConfirmPickupHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 28, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid SellerId = new("11111111-1111-1111-1111-111111111111");
    private static readonly Guid BuyerId = new("22222222-2222-2222-2222-222222222222");
    private static readonly Guid OtherMemberId = new("33333333-3333-3333-3333-333333333333");

    private static (Listing Listing, Reservation Reservation) ReservedListing()
    {
        var listing = Listing.Create(new Listing.NewListing(SellerId, "Algebra book", Category.Textbook, Condition.Good, 25m, Now)).Value;
        listing.Publish(Now.AddDays(30));
        var reservation = listing.Reserve(BuyerId, Now).Value;
        return (listing, reservation);
    }

    private static ConfirmPickupHandler Build(
        FakeListingRepository repository,
        FakePickupTokenService tokens,
        FakeSaleRecordRepository? saleRecords = null,
        FakeNotificationRepository? notifications = null,
        FakePriceSuggester? suggester = null,
        FakeUnitOfWork? unitOfWork = null,
        DateTimeOffset? now = null,
        ILogger<ConfirmPickupHandler>? logger = null)
    {
        return new ConfirmPickupHandler(
            repository,
            saleRecords ?? new FakeSaleRecordRepository(),
            notifications ?? new FakeNotificationRepository(),
            tokens,
            suggester ?? new FakePriceSuggester(),
            unitOfWork ?? new FakeUnitOfWork(),
            new FixedTimeProvider(now ?? Now.AddHours(1)),
            logger ?? NullLogger<ConfirmPickupHandler>.Instance);
    }

    [Fact]
    public async Task Given_ValidTokenAndBuyer_When_Confirming_Then_ListingSoldAndNotifiesSellerAndSavesOnce()
    {
        var (listing, reservation) = ReservedListing();
        var repo = new FakeListingRepository();
        repo.Items[listing.Id] = listing;
        var tokens = new FakePickupTokenService();
        tokens.Issue(listing.Id, reservation.Id, Now);
        var unitOfWork = new FakeUnitOfWork();
        var notifications = new FakeNotificationRepository();
        var handler = Build(repo, tokens, notifications: notifications, unitOfWork: unitOfWork);
        var command = new ConfirmPickupCommand("fake.pickup.token", BuyerId);

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.ListingId.Should().Be(listing.Id);
        result.Value.ListingTitle.Should().Be("Algebra book");
        listing.Status.Should().Be(ListingStatus.Sold);
        reservation.Status.Should().Be(ReservationStatus.Completed);
        unitOfWork.SaveCount.Should().Be(1);
        repo.UpdateCount.Should().Be(1);
        notifications.Items.Should().ContainSingle();
        notifications.Items[0].MemberId.Should().Be(SellerId);
        notifications.Items[0].Type.Should().Be(NotificationType.ListingSold);
        notifications.Items[0].Message.Should().Be("Algebra book was picked up by the buyer");
        notifications.Items[0].ListingId.Should().Be(listing.Id);
        tokens.LastVerifiedToken.Should().Be("fake.pickup.token");
    }

    [Theory]
    [InlineData("PickupToken.InvalidFormat")]
    [InlineData("PickupToken.InvalidSignature")]
    [InlineData("PickupToken.Expired")]
    public async Task Given_InvalidToken_When_Confirming_Then_ReturnsValidationWithFailureCode(string failureCode)
    {
        var (listing, reservation) = ReservedListing();
        var repo = new FakeListingRepository();
        repo.Items[listing.Id] = listing;
        var tokens = new FakePickupTokenService
        {
            NextVerification = new PickupTokenVerification(false, null, null, failureCode)
        };
        var unitOfWork = new FakeUnitOfWork();
        var handler = Build(repo, tokens, unitOfWork: unitOfWork);
        var command = new ConfirmPickupCommand("bad.token", BuyerId);

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be(failureCode);
        result.Error.Message.Should().Be("The pickup QR is not valid or has expired.");
        listing.Status.Should().Be(ListingStatus.Reserved);
        reservation.Status.Should().Be(ReservationStatus.Active);
        unitOfWork.SaveCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_TokenForUnknownListing_When_Confirming_Then_ReturnsNotFound()
    {
        var repo = new FakeListingRepository();
        var unknownListingId = Guid.NewGuid();
        var tokens = new FakePickupTokenService
        {
            NextVerification = new PickupTokenVerification(true, unknownListingId, Guid.NewGuid(), null)
        };
        var handler = Build(repo, tokens);
        var command = new ConfirmPickupCommand("fake.token", BuyerId);

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.NotFound);
        result.Error.Code.Should().Be("Listing.NotFound");
        result.Error.Message.Should().Be($"Listing '{unknownListingId}' was not found.");
    }

    [Fact]
    public async Task Given_TokenWithMissingReservation_When_Confirming_Then_ReturnsReservationNotFound()
    {
        var (listing, _) = ReservedListing();
        var repo = new FakeListingRepository();
        repo.Items[listing.Id] = listing;
        var unknownReservationId = Guid.NewGuid();
        var tokens = new FakePickupTokenService
        {
            NextVerification = new PickupTokenVerification(true, listing.Id, unknownReservationId, null)
        };
        var handler = Build(repo, tokens);
        var command = new ConfirmPickupCommand("fake.token", BuyerId);

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.NotFound);
        result.Error.Code.Should().Be("Reservation.NotFound");
        result.Error.Message.Should().Be($"Reservation '{unknownReservationId}' was not found on this listing.");
    }

    [Fact]
    public async Task Given_ValidTokenButDifferentCaller_When_Confirming_Then_ReturnsForbiddenNotBuyer()
    {
        var (listing, reservation) = ReservedListing();
        var repo = new FakeListingRepository();
        repo.Items[listing.Id] = listing;
        var tokens = new FakePickupTokenService();
        tokens.Issue(listing.Id, reservation.Id, Now);
        var unitOfWork = new FakeUnitOfWork();
        var handler = Build(repo, tokens, unitOfWork: unitOfWork);
        var command = new ConfirmPickupCommand("fake.pickup.token", OtherMemberId);

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        result.Error.Code.Should().Be("Pickup.NotBuyer");
        result.Error.Message.Should().Be("Only the buyer named on the reservation can confirm the pickup.");
        listing.Status.Should().Be(ListingStatus.Reserved);
        reservation.Status.Should().Be(ReservationStatus.Active);
        unitOfWork.SaveCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_SellerScansOwnQr_When_Confirming_Then_ReturnsForbiddenNotBuyer()
    {
        var (listing, reservation) = ReservedListing();
        var repo = new FakeListingRepository();
        repo.Items[listing.Id] = listing;
        var tokens = new FakePickupTokenService();
        tokens.Issue(listing.Id, reservation.Id, Now);
        var handler = Build(repo, tokens);
        var command = new ConfirmPickupCommand("fake.pickup.token", SellerId);

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Pickup.NotBuyer");
    }

    [Fact]
    public async Task Given_ExpiredReservationWithValidToken_When_Confirming_Then_ReturnsReservationExpired()
    {
        var (listing, reservation) = ReservedListing();
        var repo = new FakeListingRepository();
        repo.Items[listing.Id] = listing;
        var tokens = new FakePickupTokenService();
        tokens.Issue(listing.Id, reservation.Id, Now);
        var handler = Build(repo, tokens, now: Now.AddHours(48));
        var command = new ConfirmPickupCommand("fake.pickup.token", BuyerId);

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Reservation.Expired");
    }

    [Fact]
    public async Task Given_SuggesterReturnsPositivePrice_When_Confirming_Then_SavesOneSaleRecord()
    {
        var (listing, reservation) = ReservedListing();
        var repo = new FakeListingRepository();
        repo.Items[listing.Id] = listing;
        var tokens = new FakePickupTokenService();
        tokens.Issue(listing.Id, reservation.Id, Now);
        var saleRecords = new FakeSaleRecordRepository();
        var suggester = new FakePriceSuggester { SuggestedPrice = 42 };
        var handler = Build(repo, tokens, saleRecords: saleRecords, suggester: suggester);
        var command = new ConfirmPickupCommand("fake.pickup.token", BuyerId);

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        saleRecords.Items.Should().ContainSingle();
        saleRecords.Items[0].ListingId.Should().Be(listing.Id);
        saleRecords.Items[0].SuggestedPrice.Should().Be(42m);
        saleRecords.Items[0].SoldPrice.Should().Be(25m);
    }

    [Fact]
    public async Task Given_SuggesterThrows_When_Confirming_Then_SaleSucceedsAndLogsOneWarning()
    {
        var (listing, reservation) = ReservedListing();
        var repo = new FakeListingRepository();
        repo.Items[listing.Id] = listing;
        var tokens = new FakePickupTokenService();
        tokens.Issue(listing.Id, reservation.Id, Now);
        var saleRecords = new FakeSaleRecordRepository();
        var suggester = new FakePriceSuggester { ThrowOnSuggest = true };
        var logger = new FakeLogger<ConfirmPickupHandler>();
        var handler = Build(repo, tokens, saleRecords: saleRecords, suggester: suggester, logger: logger);
        var command = new ConfirmPickupCommand("fake.pickup.token", BuyerId);

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        saleRecords.Items.Should().BeEmpty();
        logger.Entries.Should().Equal(new FakeLogger<ConfirmPickupHandler>.LogEntry(
            LogLevel.Warning,
            "Price suggester threw while recording a sale; no SaleRecord saved for this confirmation."));
    }

    [Fact]
    public async Task Given_SuggesterReturnsZero_When_Confirming_Then_SaleSucceedsAndLogsOneWarningWithListingId()
    {
        var (listing, reservation) = ReservedListing();
        var repo = new FakeListingRepository();
        repo.Items[listing.Id] = listing;
        var tokens = new FakePickupTokenService();
        tokens.Issue(listing.Id, reservation.Id, Now);
        var saleRecords = new FakeSaleRecordRepository();
        var suggester = new FakePriceSuggester { SuggestedPrice = 0 };
        var logger = new FakeLogger<ConfirmPickupHandler>();
        var handler = Build(repo, tokens, saleRecords: saleRecords, suggester: suggester, logger: logger);
        var command = new ConfirmPickupCommand("fake.pickup.token", BuyerId);

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        saleRecords.Items.Should().BeEmpty();
        logger.Entries.Should().Equal(new FakeLogger<ConfirmPickupHandler>.LogEntry(
            LogLevel.Warning,
            $"Price suggester returned no usable suggestion (<= 0) for listing {listing.Id}; no SaleRecord saved."));
    }

    [Fact]
    public async Task Given_SuggesterReturnsPositivePrice_When_Confirming_Then_LogsNothing()
    {
        var (listing, reservation) = ReservedListing();
        var repo = new FakeListingRepository();
        repo.Items[listing.Id] = listing;
        var tokens = new FakePickupTokenService();
        tokens.Issue(listing.Id, reservation.Id, Now);
        var logger = new FakeLogger<ConfirmPickupHandler>();
        var handler = Build(repo, tokens, suggester: new FakePriceSuggester { SuggestedPrice = 42 }, logger: logger);
        var command = new ConfirmPickupCommand("fake.pickup.token", BuyerId);

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        logger.Entries.Should().BeEmpty();
    }
}
