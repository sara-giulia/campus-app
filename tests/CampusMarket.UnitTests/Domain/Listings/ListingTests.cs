using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Listings;

namespace CampusMarket.UnitTests.Domain.Listings;

public class ListingTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);

    private static Listing DraftListing()
    {
        return Listing.Create(new Listing.NewListing(Guid.NewGuid(), "Algebra book", Category.Textbook, Condition.Good, 25m, Now)).Value;
    }

    private static Listing ActiveListing()
    {
        var listing = DraftListing();
        listing.Publish(Now.AddDays(30));
        return listing;
    }

    [Fact]
    public void Given_ValidData_When_Creating_Then_ReturnsDraftListingWithVersionOne()
    {
        var sellerId = Guid.NewGuid();

        var result = Listing.Create(new Listing.NewListing(sellerId, "  Algebra book  ", Category.Textbook, Condition.Good, 25m, Now));

        result.IsSuccess.Should().BeTrue();
        result.Value.Id.Should().NotBe(Guid.Empty);
        result.Value.SellerId.Should().Be(sellerId);
        result.Value.Title.Should().Be("Algebra book");
        result.Value.Category.Should().Be(Category.Textbook);
        result.Value.Condition.Should().Be(Condition.Good);
        result.Value.Price!.Amount.Should().Be(25m);
        result.Value.Status.Should().Be(ListingStatus.Draft);
        result.Value.Version.Should().Be(1);
        result.Value.CreatedAt.Should().Be(Now);
        result.Value.Reservations.Should().BeEmpty();
    }

    [Fact]
    public void Given_EmptySellerId_When_Creating_Then_ReturnsValidationError()
    {
        var result = Listing.Create(new Listing.NewListing(Guid.Empty, "Algebra book", Category.Textbook, Condition.Good, 25m, Now));

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Listing.SellerEmpty");
        result.Error.Message.Should().Be("Seller id must not be empty.");
    }

    [Fact]
    public void Given_UndefinedCategory_When_Creating_Then_ReturnsValidationError()
    {
        var result = Listing.Create(new Listing.NewListing(Guid.NewGuid(), "Algebra book", (Category)99, Condition.Good, 25m, Now));

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Listing.CategoryInvalid");
        result.Error.Message.Should().Be("Unknown category.");
    }

    [Fact]
    public void Given_UndefinedCondition_When_Creating_Then_ReturnsValidationError()
    {
        var result = Listing.Create(new Listing.NewListing(Guid.NewGuid(), "Algebra book", Category.Textbook, (Condition)99, 25m, Now));

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Listing.ConditionInvalid");
        result.Error.Message.Should().Be("Unknown condition.");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Given_EmptyTitle_When_Creating_Then_ReturnsValidationError(string? title)
    {
        var result = Listing.Create(new Listing.NewListing(Guid.NewGuid(), title!, Category.Textbook, Condition.Good, 25m, Now));

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Listing.TitleEmpty");
        result.Error.Message.Should().Be("Title must not be empty.");
    }

    [Fact]
    public void Given_TitleLongerThanMax_When_Creating_Then_ReturnsValidationError()
    {
        var longTitle = new string('a', Listing.MaxTitleLength + 1);

        var result = Listing.Create(new Listing.NewListing(Guid.NewGuid(), longTitle, Category.Textbook, Condition.Good, 25m, Now));

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Listing.TitleTooLong");
        result.Error.Message.Should().Be("Title must have at most 100 characters.");
    }

    [Fact]
    public void Given_TitleAtMaxLength_When_Creating_Then_Succeeds()
    {
        var title = new string('a', Listing.MaxTitleLength);

        var result = Listing.Create(new Listing.NewListing(Guid.NewGuid(), title, Category.Textbook, Condition.Good, 25m, Now));

        result.IsSuccess.Should().BeTrue();
        result.Value.Title.Should().Be(title);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Given_InvalidPrice_When_Creating_Then_ReturnsValidationError(decimal price)
    {
        var result = Listing.Create(new Listing.NewListing(Guid.NewGuid(), "Algebra book", Category.Textbook, Condition.Good, price, Now));

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Money.Invalid");
        result.Error.Message.Should().Be("Price must be greater than 0.");
    }

    [Fact]
    public void Given_PriceAboveMaximum_When_Creating_Then_ReturnsValidationError()
    {
        var result = Listing.Create(new Listing.NewListing(Guid.NewGuid(), "Algebra book", Category.Textbook, Condition.Good, Money.MaxAmount + 0.01m, Now));

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Money.TooHigh");
        result.Error.Message.Should().Be($"Price must be at most {Money.MaxAmount} lei.");
    }

    [Fact]
    public void Given_NoDescription_When_Creating_Then_DescriptionIsNull()
    {
        var result = Listing.Create(new Listing.NewListing(Guid.NewGuid(), "Algebra book", Category.Textbook, Condition.Good, 25m, Now));

        result.IsSuccess.Should().BeTrue();
        result.Value.Description.Should().BeNull();
    }

    [Fact]
    public void Given_DescriptionWithWhitespace_When_Creating_Then_StoredTrimmed()
    {
        var result = Listing.Create(new Listing.NewListing(
            Guid.NewGuid(), "Algebra book", Category.Textbook, Condition.Good, 25m, Now,
            "  Looks almost new, no highlights.  "));

        result.IsSuccess.Should().BeTrue();
        result.Value.Description.Should().Be("Looks almost new, no highlights.");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Given_BlankDescription_When_Creating_Then_StoredAsNull(string description)
    {
        var result = Listing.Create(new Listing.NewListing(
            Guid.NewGuid(), "Algebra book", Category.Textbook, Condition.Good, 25m, Now, description));

        result.IsSuccess.Should().BeTrue();
        result.Value.Description.Should().BeNull();
    }

    [Fact]
    public void Given_DescriptionAtMaxLength_When_Creating_Then_Succeeds()
    {
        var description = new string('a', Listing.MaxDescriptionLength);

        var result = Listing.Create(new Listing.NewListing(
            Guid.NewGuid(), "Algebra book", Category.Textbook, Condition.Good, 25m, Now, description));

        result.IsSuccess.Should().BeTrue();
        result.Value.Description.Should().Be(description);
    }

    [Fact]
    public void Given_DescriptionLongerThanMax_When_Creating_Then_ReturnsValidationError()
    {
        var description = new string('a', Listing.MaxDescriptionLength + 1);

        var result = Listing.Create(new Listing.NewListing(
            Guid.NewGuid(), "Algebra book", Category.Textbook, Condition.Good, 25m, Now, description));

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Listing.DescriptionTooLong");
        result.Error.Message.Should().Be("Description must have at most 1000 characters.");
    }

    [Fact]
    public void Given_DraftListing_When_UpdatingDetailsWithValidData_Then_UpdatesFieldsAndIncrementsVersion()
    {
        var listing = DraftListing();

        var result = listing.UpdateDetails(new Listing.ListingEdits("  New title  ", Category.Electronics, Condition.New, 50m));

        result.IsSuccess.Should().BeTrue();
        listing.Title.Should().Be("New title");
        listing.Category.Should().Be(Category.Electronics);
        listing.Condition.Should().Be(Condition.New);
        listing.Price!.Amount.Should().Be(50m);
        listing.Version.Should().Be(2);
    }

    [Fact]
    public void Given_DraftListing_When_UpdatingWithUndefinedCategory_Then_ReturnsValidationError()
    {
        var listing = DraftListing();

        var result = listing.UpdateDetails(new Listing.ListingEdits("Algebra book", (Category)99, Condition.Good, 25m));

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Listing.CategoryInvalid");
        result.Error.Message.Should().Be("Unknown category.");
        listing.Version.Should().Be(1);
    }

    [Fact]
    public void Given_DraftListing_When_UpdatingWithUndefinedCondition_Then_ReturnsValidationError()
    {
        var listing = DraftListing();

        var result = listing.UpdateDetails(new Listing.ListingEdits("Algebra book", Category.Textbook, (Condition)99, 25m));

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Listing.ConditionInvalid");
        result.Error.Message.Should().Be("Unknown condition.");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void Given_DraftListing_When_UpdatingWithEmptyTitle_Then_ReturnsValidationError(string? title)
    {
        var listing = DraftListing();

        var result = listing.UpdateDetails(new Listing.ListingEdits(title!, Category.Textbook, Condition.Good, 25m));

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Listing.TitleEmpty");
        result.Error.Message.Should().Be("Title must not be empty.");
    }

    [Fact]
    public void Given_DraftListing_When_UpdatingWithTitleTooLong_Then_ReturnsValidationError()
    {
        var listing = DraftListing();
        var longTitle = new string('a', Listing.MaxTitleLength + 1);

        var result = listing.UpdateDetails(new Listing.ListingEdits(longTitle, Category.Textbook, Condition.Good, 25m));

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Listing.TitleTooLong");
        result.Error.Message.Should().Be("Title must have at most 100 characters.");
    }

    [Fact]
    public void Given_DraftListing_When_UpdatingWithInvalidPrice_Then_ReturnsValidationError()
    {
        var listing = DraftListing();

        var result = listing.UpdateDetails(new Listing.ListingEdits("Algebra book", Category.Textbook, Condition.Good, 0m));

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Money.Invalid");
        result.Error.Message.Should().Be("Price must be greater than 0.");
    }

    [Fact]
    public void Given_DraftListing_When_UpdatingWithDescription_Then_StoresTrimmedDescription()
    {
        var listing = DraftListing();

        var result = listing.UpdateDetails(new Listing.ListingEdits(
            "Algebra book", Category.Textbook, Condition.Good, 25m, "  Great condition.  "));

        result.IsSuccess.Should().BeTrue();
        listing.Description.Should().Be("Great condition.");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Given_DraftListing_When_UpdatingWithBlankDescription_Then_DescriptionIsNull(string description)
    {
        var listing = DraftListing();

        var result = listing.UpdateDetails(new Listing.ListingEdits(
            "Algebra book", Category.Textbook, Condition.Good, 25m, description));

        result.IsSuccess.Should().BeTrue();
        listing.Description.Should().BeNull();
    }

    [Fact]
    public void Given_DraftListing_When_UpdatingWithDescriptionAtMaxLength_Then_Succeeds()
    {
        var listing = DraftListing();
        var description = new string('a', Listing.MaxDescriptionLength);

        var result = listing.UpdateDetails(new Listing.ListingEdits(
            "Algebra book", Category.Textbook, Condition.Good, 25m, description));

        result.IsSuccess.Should().BeTrue();
        listing.Description.Should().Be(description);
    }

    [Fact]
    public void Given_DraftListing_When_UpdatingWithDescriptionTooLong_Then_ReturnsValidationError()
    {
        var listing = DraftListing();
        var description = new string('a', Listing.MaxDescriptionLength + 1);

        var result = listing.UpdateDetails(new Listing.ListingEdits(
            "Algebra book", Category.Textbook, Condition.Good, 25m, description));

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Listing.DescriptionTooLong");
        result.Error.Message.Should().Be("Description must have at most 1000 characters.");
        listing.Description.Should().BeNull();
        listing.Version.Should().Be(1);
    }

    [Fact]
    public void Given_DraftListing_When_UpdatingWithoutDescription_Then_DescriptionIsNull()
    {
        var listing = DraftListing();

        var result = listing.UpdateDetails(new Listing.ListingEdits(
            "Algebra book", Category.Textbook, Condition.Good, 25m));

        result.IsSuccess.Should().BeTrue();
        listing.Description.Should().BeNull();
    }

    [Fact]
    public void Given_CustomPickup_When_Creating_Then_StoresItAndLeavesPickupPointIdNull()
    {
        var custom = CustomPickup.Create(47.1585, 27.6014, "Kaufland Marasti").Value;

        var result = Listing.Create(new Listing.NewListing(
            Guid.NewGuid(), "Algebra book", Category.Textbook, Condition.Good, 25m, Now,
            CustomPickup: custom));

        result.IsSuccess.Should().BeTrue();
        result.Value.PickupPointId.Should().BeNull();
        result.Value.CustomPickup.Should().BeSameAs(custom);
    }

    [Fact]
    public void Given_BothPickupPointIdAndCustomPickup_When_Creating_Then_ReturnsPickupAmbiguous()
    {
        var custom = CustomPickup.Create(47.1585, 27.6014, "Kaufland Marasti").Value;

        var result = Listing.Create(new Listing.NewListing(
            Guid.NewGuid(), "Algebra book", Category.Textbook, Condition.Good, 25m, Now,
            PickupPointId: Guid.NewGuid(), CustomPickup: custom));

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Listing.PickupAmbiguous");
    }

    [Fact]
    public void Given_DraftListingWithPickupPoint_When_UpdatingToCustomPickup_Then_SwapsThem()
    {
        var pickupPointId = Guid.NewGuid();
        var listing = Listing.Create(new Listing.NewListing(
            Guid.NewGuid(), "Algebra book", Category.Textbook, Condition.Good, 25m, Now,
            PickupPointId: pickupPointId)).Value;
        var custom = CustomPickup.Create(47.1585, 27.6014, "Kaufland Marasti").Value;

        var result = listing.UpdateDetails(new Listing.ListingEdits(
            "Algebra book", Category.Textbook, Condition.Good, 25m, CustomPickup: custom));

        result.IsSuccess.Should().BeTrue();
        listing.PickupPointId.Should().BeNull();
        listing.CustomPickup.Should().BeSameAs(custom);
    }

    [Fact]
    public void Given_DraftListingWithCustomPickup_When_UpdatingToPickupPoint_Then_SwapsThem()
    {
        var custom = CustomPickup.Create(47.1585, 27.6014, "Kaufland Marasti").Value;
        var listing = Listing.Create(new Listing.NewListing(
            Guid.NewGuid(), "Algebra book", Category.Textbook, Condition.Good, 25m, Now,
            CustomPickup: custom)).Value;
        var pickupPointId = Guid.NewGuid();

        var result = listing.UpdateDetails(new Listing.ListingEdits(
            "Algebra book", Category.Textbook, Condition.Good, 25m, PickupPointId: pickupPointId));

        result.IsSuccess.Should().BeTrue();
        listing.PickupPointId.Should().Be(pickupPointId);
        listing.CustomPickup.Should().BeNull();
    }

    [Fact]
    public void Given_BothPickupPointIdAndCustomPickup_When_Updating_Then_ReturnsPickupAmbiguous()
    {
        var listing = DraftListing();
        var custom = CustomPickup.Create(47.1585, 27.6014, "Kaufland Marasti").Value;

        var result = listing.UpdateDetails(new Listing.ListingEdits(
            "Algebra book", Category.Textbook, Condition.Good, 25m,
            PickupPointId: Guid.NewGuid(), CustomPickup: custom));

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Listing.PickupAmbiguous");
        listing.Version.Should().Be(1);
    }

    [Fact]
    public void Given_DraftListing_When_Publishing_Then_BecomesActiveAndIncrementsVersion()
    {
        var listing = DraftListing();

        var result = listing.Publish(Now.AddDays(30));

        result.IsSuccess.Should().BeTrue();
        listing.Status.Should().Be(ListingStatus.Active);
        listing.Version.Should().Be(2);
    }

    [Fact]
    public void Given_ActiveListing_When_Publishing_Then_ReturnsValidationError()
    {
        var listing = ActiveListing();

        var result = listing.Publish(Now.AddDays(30));

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Listing.NotDraft");
        result.Error.Message.Should().Be("Only a draft listing can be published.");
        listing.Version.Should().Be(2);
    }

    [Fact]
    public void Given_ActiveListing_When_BuyerReserves_Then_ReservationIsCreatedAndListingBecomesReserved()
    {
        var listing = ActiveListing();
        var buyerId = Guid.NewGuid();

        var result = listing.Reserve(buyerId, Now);

        result.IsSuccess.Should().BeTrue();
        result.Value.MemberId.Should().Be(buyerId);
        result.Value.ListingId.Should().Be(listing.Id);
        result.Value.Status.Should().Be(ReservationStatus.Active);
        listing.Status.Should().Be(ListingStatus.Reserved);
        listing.Version.Should().Be(3);
        listing.Reservations.Should().ContainSingle();
    }

    [Fact]
    public void Given_DraftListing_When_Reserving_Then_ReturnsValidationError()
    {
        var listing = DraftListing();

        var result = listing.Reserve(Guid.NewGuid(), Now);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Listing.NotActive");
        result.Error.Message.Should().Be("Only an active listing can be reserved.");
    }

    [Fact]
    public void Given_ActiveListing_When_ReservingWithEmptyBuyerId_Then_ReturnsValidationError()
    {
        var listing = ActiveListing();

        var result = listing.Reserve(Guid.Empty, Now);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Reservation.InvalidBuyer");
        result.Error.Message.Should().Be("Buyer id must not be empty.");
    }

    [Fact]
    public void Given_ActiveListing_When_SellerReservesOwnListing_Then_ReturnsValidationError()
    {
        var listing = ActiveListing();

        var result = listing.Reserve(listing.SellerId, Now);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Reservation.OwnListing");
        result.Error.Message.Should().Be("A seller cannot reserve their own listing.");
    }

    [Fact]
    public void Given_ReservedListing_When_CancellingReservation_Then_BecomesActiveAndIncrementsVersion()
    {
        var listing = ActiveListing();
        var reservation = listing.Reserve(Guid.NewGuid(), Now).Value;

        var result = listing.CancelReservation(reservation.Id);

        result.IsSuccess.Should().BeTrue();
        listing.Status.Should().Be(ListingStatus.Active);
        listing.Version.Should().Be(4);
        reservation.Status.Should().Be(ReservationStatus.Cancelled);
    }

    [Fact]
    public void Given_ReservedListing_When_CancellingUnknownReservation_Then_ReturnsNotFound()
    {
        var listing = ActiveListing();
        listing.Reserve(Guid.NewGuid(), Now);

        var result = listing.CancelReservation(Guid.NewGuid());

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.NotFound);
        result.Error.Code.Should().Be("Reservation.NotFound");
        result.Error.Message.Should().Be("Reservation not found.");
    }

    [Fact]
    public void Given_ListingWithCancelledReservation_When_CancellingItAgain_Then_ReturnsValidationError()
    {
        var listing = ActiveListing();
        var reservation = listing.Reserve(Guid.NewGuid(), Now).Value;
        listing.CancelReservation(reservation.Id);

        var result = listing.CancelReservation(reservation.Id);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Reservation.NotActive");
        result.Error.Message.Should().Be("Only an active reservation can be cancelled.");
    }

    [Fact]
    public void Given_ReservedListing_When_ConfirmingSaleBeforeExpiry_Then_BecomesSoldAndReservationCompleted()
    {
        var listing = ActiveListing();
        var reservation = listing.Reserve(Guid.NewGuid(), Now).Value;
        var versionBefore = listing.Version;

        var result = listing.ConfirmSale(reservation.Id, Now.AddHours(1));

        result.IsSuccess.Should().BeTrue();
        listing.Status.Should().Be(ListingStatus.Sold);
        listing.Version.Should().Be(versionBefore + 1);
        reservation.Status.Should().Be(ReservationStatus.Completed);
    }

    [Fact]
    public void Given_ReservedListing_When_ConfirmingSaleOneSecondBeforeExpiry_Then_Succeeds()
    {
        var listing = ActiveListing();
        var reservation = listing.Reserve(Guid.NewGuid(), Now).Value;

        var result = listing.ConfirmSale(reservation.Id, Now.AddHours(48).AddSeconds(-1));

        result.IsSuccess.Should().BeTrue();
        listing.Status.Should().Be(ListingStatus.Sold);
        reservation.Status.Should().Be(ReservationStatus.Completed);
    }

    [Fact]
    public void Given_ReservedListing_When_ConfirmingSaleWithUnknownReservationId_Then_ReturnsReservationNotFound()
    {
        var listing = ActiveListing();
        listing.Reserve(Guid.NewGuid(), Now);
        var statusBefore = listing.Status;
        var versionBefore = listing.Version;

        var result = listing.ConfirmSale(Guid.NewGuid(), Now.AddHours(1));

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.NotFound);
        result.Error.Code.Should().Be("Reservation.NotFound");
        result.Error.Message.Should().Be("Reservation not found.");
        listing.Status.Should().Be(statusBefore);
        listing.Version.Should().Be(versionBefore);
    }

    [Fact]
    public void Given_ListingWithCancelledReservation_When_ConfirmingSale_Then_ReturnsReservationNotActive()
    {
        var listing = ActiveListing();
        var reservation = listing.Reserve(Guid.NewGuid(), Now).Value;
        listing.CancelReservation(reservation.Id);
        var statusBefore = listing.Status;
        var versionBefore = listing.Version;

        var result = listing.ConfirmSale(reservation.Id, Now.AddHours(1));

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Reservation.NotActive");
        result.Error.Message.Should().Be("Only an active reservation can be completed.");
        listing.Status.Should().Be(statusBefore);
        listing.Version.Should().Be(versionBefore);
    }

    [Fact]
    public void Given_SoldListing_When_ConfirmingSaleAgain_Then_ReturnsReservationNotActive()
    {
        var listing = ActiveListing();
        var reservation = listing.Reserve(Guid.NewGuid(), Now).Value;
        listing.ConfirmSale(reservation.Id, Now.AddHours(1));
        var statusBefore = listing.Status;
        var versionBefore = listing.Version;

        var result = listing.ConfirmSale(reservation.Id, Now.AddHours(2));

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Reservation.NotActive");
        result.Error.Message.Should().Be("Only an active reservation can be completed.");
        listing.Status.Should().Be(statusBefore);
        listing.Version.Should().Be(versionBefore);
    }

    [Fact]
    public void Given_ReservedListing_When_ConfirmingSaleAtExactExpiry_Then_ReturnsReservationExpired()
    {
        var listing = ActiveListing();
        var reservation = listing.Reserve(Guid.NewGuid(), Now).Value;
        var statusBefore = listing.Status;
        var versionBefore = listing.Version;

        var result = listing.ConfirmSale(reservation.Id, Now.AddHours(48));

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Reservation.Expired");
        result.Error.Message.Should().Be("The reservation has expired.");
        listing.Status.Should().Be(statusBefore);
        listing.Version.Should().Be(versionBefore);
    }

    [Fact]
    public void Given_SoldListing_When_UpdatingDetailsWithValidData_Then_ReturnsListingSoldAndDoesNotChange()
    {
        var listing = ActiveListing();
        var reservation = listing.Reserve(Guid.NewGuid(), Now).Value;
        listing.ConfirmSale(reservation.Id, Now.AddHours(1));
        var titleBefore = listing.Title;
        var categoryBefore = listing.Category;
        var conditionBefore = listing.Condition;
        var priceBefore = listing.Price!.Amount;
        var versionBefore = listing.Version;

        var result = listing.UpdateDetails(new Listing.ListingEdits("New title", Category.Electronics, Condition.New, 50m));

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Listing.Sold");
        result.Error.Message.Should().Be("A sold listing cannot be changed.");
        listing.Title.Should().Be(titleBefore);
        listing.Category.Should().Be(categoryBefore);
        listing.Condition.Should().Be(conditionBefore);
        listing.Price.Amount.Should().Be(priceBefore);
        listing.Version.Should().Be(versionBefore);
    }

    [Fact]
    public void Given_SoldListing_When_UpdatingDetailsWithEmptyTitle_Then_ReturnsListingSoldBeforeTitleCheck()
    {
        var listing = ActiveListing();
        var reservation = listing.Reserve(Guid.NewGuid(), Now).Value;
        listing.ConfirmSale(reservation.Id, Now.AddHours(1));

        var result = listing.UpdateDetails(new Listing.ListingEdits("", Category.Textbook, Condition.Good, 25m));

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Listing.Sold");
        result.Error.Message.Should().Be("A sold listing cannot be changed.");
    }

    [Fact]
    public void Given_SoldListing_When_Publishing_Then_ReturnsNotDraftError()
    {
        var listing = ActiveListing();
        var reservation = listing.Reserve(Guid.NewGuid(), Now).Value;
        listing.ConfirmSale(reservation.Id, Now.AddHours(1));

        var result = listing.Publish(Now.AddDays(30));

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Listing.NotDraft");
        result.Error.Message.Should().Be("Only a draft listing can be published.");
    }

    [Fact]
    public void Given_SoldListing_When_Reserving_Then_ReturnsNotActiveError()
    {
        var listing = ActiveListing();
        var reservation = listing.Reserve(Guid.NewGuid(), Now).Value;
        listing.ConfirmSale(reservation.Id, Now.AddHours(1));

        var result = listing.Reserve(Guid.NewGuid(), Now);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Listing.NotActive");
        result.Error.Message.Should().Be("Only an active listing can be reserved.");
    }

    [Fact]
    public void Given_ReservedListing_When_ExpiringOneSecondBeforeExpiry_Then_ReturnsZeroAndNothingChanges()
    {
        var listing = ActiveListing();
        var reservation = listing.Reserve(Guid.NewGuid(), Now).Value;
        var versionBefore = listing.Version;

        var expired = listing.ExpireReservations(Now.AddHours(48).AddSeconds(-1));

        expired.Should().Be(0);
        listing.Status.Should().Be(ListingStatus.Reserved);
        listing.Version.Should().Be(versionBefore);
        reservation.Status.Should().Be(ReservationStatus.Active);
    }

    [Fact]
    public void Given_ReservedListing_When_ExpiringAtExactExpiry_Then_ReservationExpiresAndListingBecomesActive()
    {
        var listing = ActiveListing();
        var reservation = listing.Reserve(Guid.NewGuid(), Now).Value;
        var versionBefore = listing.Version;

        var expired = listing.ExpireReservations(Now.AddHours(48));

        expired.Should().Be(1);
        reservation.Status.Should().Be(ReservationStatus.Expired);
        listing.Status.Should().Be(ListingStatus.Active);
        listing.Version.Should().Be(versionBefore + 1);
    }

    [Fact]
    public void Given_ListingWithCancelledReservation_When_Expiring_Then_ReturnsZeroAndNothingChanges()
    {
        var listing = ActiveListing();
        var reservation = listing.Reserve(Guid.NewGuid(), Now).Value;
        listing.CancelReservation(reservation.Id);
        var statusBefore = listing.Status;
        var versionBefore = listing.Version;

        var expired = listing.ExpireReservations(Now.AddHours(48));

        expired.Should().Be(0);
        listing.Status.Should().Be(statusBefore);
        listing.Version.Should().Be(versionBefore);
        reservation.Status.Should().Be(ReservationStatus.Cancelled);
    }

    [Fact]
    public void Given_SoldListing_When_Expiring_Then_ReturnsZeroAndNothingChanges()
    {
        var listing = ActiveListing();
        var reservation = listing.Reserve(Guid.NewGuid(), Now).Value;
        listing.ConfirmSale(reservation.Id, Now.AddHours(1));
        var statusBefore = listing.Status;
        var versionBefore = listing.Version;

        var expired = listing.ExpireReservations(Now.AddHours(48));

        expired.Should().Be(0);
        listing.Status.Should().Be(statusBefore);
        listing.Version.Should().Be(versionBefore);
        reservation.Status.Should().Be(ReservationStatus.Completed);
    }

    [Fact]
    public void Given_DraftListingWithNoReservations_When_Expiring_Then_ReturnsZeroAndNothingChanges()
    {
        var listing = DraftListing();
        var statusBefore = listing.Status;
        var versionBefore = listing.Version;

        var expired = listing.ExpireReservations(Now.AddHours(48));

        expired.Should().Be(0);
        listing.Status.Should().Be(statusBefore);
        listing.Version.Should().Be(versionBefore);
    }

    [Fact]
    public void Given_ReservedListing_When_ExpiringTwice_Then_SecondCallReturnsZero()
    {
        var listing = ActiveListing();
        listing.Reserve(Guid.NewGuid(), Now);
        listing.ExpireReservations(Now.AddHours(48));
        var statusBefore = listing.Status;
        var versionBefore = listing.Version;

        var expired = listing.ExpireReservations(Now.AddHours(48));

        expired.Should().Be(0);
        listing.Status.Should().Be(statusBefore);
        listing.Version.Should().Be(versionBefore);
    }

    [Fact]
    public void Given_ListingWithExpiredReservation_When_AnotherBuyerReserves_Then_Succeeds()
    {
        var listing = ActiveListing();
        listing.Reserve(Guid.NewGuid(), Now);
        listing.ExpireReservations(Now.AddHours(48));
        var otherBuyerId = Guid.NewGuid();

        var result = listing.Reserve(otherBuyerId, Now.AddHours(48));

        result.IsSuccess.Should().BeTrue();
        result.Value.MemberId.Should().Be(otherBuyerId);
        listing.Status.Should().Be(ListingStatus.Reserved);
        listing.Reservations.Should().HaveCount(2);
    }

    [Fact]
    public void Given_ActiveListing_When_Hiding_Then_ListingIsHiddenAndVersionIncrements()
    {
        var listing = ActiveListing();
        var versionBefore = listing.Version;

        var result = listing.Hide();

        result.IsSuccess.Should().BeTrue();
        listing.Status.Should().Be(ListingStatus.Hidden);
        listing.Version.Should().Be(versionBefore + 1);
    }

    [Fact]
    public void Given_ReservedListing_When_Hiding_Then_ReservationIsCancelledAndListingIsHidden()
    {
        var listing = ActiveListing();
        var reservation = listing.Reserve(Guid.NewGuid(), Now).Value;
        var versionBefore = listing.Version;

        var result = listing.Hide();

        result.IsSuccess.Should().BeTrue();
        listing.Status.Should().Be(ListingStatus.Hidden);
        reservation.Status.Should().Be(ReservationStatus.Cancelled);
        listing.Version.Should().Be(versionBefore + 1);
    }

    [Fact]
    public void Given_DraftListing_When_Hiding_Then_ReturnsCannotHideAndNothingChanges()
    {
        var listing = DraftListing();
        var versionBefore = listing.Version;

        var result = listing.Hide();

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Listing.CannotHide");
        result.Error.Message.Should().Be("Only an active or reserved listing can be hidden.");
        listing.Status.Should().Be(ListingStatus.Draft);
        listing.Version.Should().Be(versionBefore);
    }

    [Fact]
    public void Given_SoldListing_When_Hiding_Then_ReturnsCannotHideAndNothingChanges()
    {
        var listing = ActiveListing();
        var reservation = listing.Reserve(Guid.NewGuid(), Now).Value;
        listing.ConfirmSale(reservation.Id, Now.AddHours(1));
        var versionBefore = listing.Version;

        var result = listing.Hide();

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Listing.CannotHide");
        result.Error.Message.Should().Be("Only an active or reserved listing can be hidden.");
        listing.Status.Should().Be(ListingStatus.Sold);
        listing.Version.Should().Be(versionBefore);
    }

    [Fact]
    public void Given_HiddenListing_When_Hiding_Then_ReturnsAlreadyHiddenAndNothingChanges()
    {
        var listing = ActiveListing();
        listing.Hide();
        var versionBefore = listing.Version;

        var result = listing.Hide();

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Listing.AlreadyHidden");
        result.Error.Message.Should().Be("The listing is already hidden.");
        listing.Status.Should().Be(ListingStatus.Hidden);
        listing.Version.Should().Be(versionBefore);
    }

    [Fact]
    public void Given_CategoryAndCondition_When_RequiringClassification_Then_ReturnsBothValues()
    {
        var result = Listing.RequireClassification(Category.Electronics, Condition.Worn);

        result.IsSuccess.Should().BeTrue();
        result.Value.Category.Should().Be(Category.Electronics);
        result.Value.Condition.Should().Be(Condition.Worn);
    }

    [Fact]
    public void Given_NullCategory_When_RequiringClassification_Then_ReturnsCategoryRequired()
    {
        var result = Listing.RequireClassification(null, Condition.Good);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Listing.CategoryRequired");
        result.Error.Message.Should().Be("Category is required.");
    }

    [Fact]
    public void Given_NullCondition_When_RequiringClassification_Then_ReturnsConditionRequired()
    {
        var result = Listing.RequireClassification(Category.Textbook, null);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Listing.ConditionRequired");
        result.Error.Message.Should().Be("Condition is required.");
    }

    [Fact]
    public void Given_BothNull_When_RequiringClassification_Then_ReturnsCategoryRequiredFirst()
    {
        var result = Listing.RequireClassification(null, null);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Listing.CategoryRequired");
        result.Error.Message.Should().Be("Category is required.");
    }

    private static readonly Guid VisibilitySellerId = new("11111111-1111-1111-1111-111111111111");
    private static readonly Guid VisibilityOtherMemberId = new("22222222-2222-2222-2222-222222222222");
    private static readonly Guid VisibilityAdminId = new("33333333-3333-3333-3333-333333333333");

    private static Listing DraftOf(Guid sellerId) =>
        Listing.Create(new Listing.NewListing(sellerId, "Algebra book", Category.Textbook, Condition.Good, 25m, Now)).Value;

    [Fact]
    public void Given_Draft_When_SellerAsks_Then_IsVisible()
    {
        DraftOf(VisibilitySellerId).IsVisibleTo(VisibilitySellerId, false).Should().BeTrue();
    }

    [Fact]
    public void Given_Draft_When_OtherMemberAsks_Then_IsNotVisible()
    {
        DraftOf(VisibilitySellerId).IsVisibleTo(VisibilityOtherMemberId, false).Should().BeFalse();
    }

    [Fact]
    public void Given_Draft_When_AnonymousAsks_Then_IsNotVisible()
    {
        DraftOf(VisibilitySellerId).IsVisibleTo(null, false).Should().BeFalse();
    }

    [Fact]
    public void Given_Draft_When_AdminAsks_Then_IsVisible()
    {
        DraftOf(VisibilitySellerId).IsVisibleTo(VisibilityAdminId, true).Should().BeTrue();
    }

    [Fact]
    public void Given_ActiveListing_When_AnonymousAsks_Then_IsVisible()
    {
        var listing = DraftOf(VisibilitySellerId);
        listing.Publish(Now.AddDays(30));

        listing.IsVisibleTo(null, false).Should().BeTrue();
    }

    private static Listing HiddenOf(Guid sellerId)
    {
        var listing = DraftOf(sellerId);
        listing.Publish(Now.AddDays(30));
        listing.Hide();
        return listing;
    }

    [Fact]
    public void Given_HiddenListing_When_SellerAsks_Then_IsVisible()
    {
        HiddenOf(VisibilitySellerId).IsVisibleTo(VisibilitySellerId, false).Should().BeTrue();
    }

    [Fact]
    public void Given_HiddenListing_When_AdminAsks_Then_IsVisible()
    {
        HiddenOf(VisibilitySellerId).IsVisibleTo(VisibilityAdminId, true).Should().BeTrue();
    }

    [Fact]
    public void Given_HiddenListing_When_OtherMemberAsks_Then_IsNotVisible()
    {
        HiddenOf(VisibilitySellerId).IsVisibleTo(VisibilityOtherMemberId, false).Should().BeFalse();
    }

    [Fact]
    public void Given_HiddenListing_When_AnonymousAsks_Then_IsNotVisible()
    {
        HiddenOf(VisibilitySellerId).IsVisibleTo(null, false).Should().BeFalse();
    }

    [Theory]
    [InlineData(ListingStatus.Active)]
    [InlineData(ListingStatus.Reserved)]
    [InlineData(ListingStatus.Sold)]
    [InlineData(ListingStatus.Expired)]
    public void Given_PublicStatus_When_AnonymousOrOtherMemberAsks_Then_IsVisible(ListingStatus status)
    {
        var listing = ListingIn(status);

        listing.IsVisibleTo(null, false).Should().BeTrue();
        listing.IsVisibleTo(VisibilityOtherMemberId, false).Should().BeTrue();
    }

    // ---- Listing expiry ----

    private static readonly DateTimeOffset ExpiryDate = Now.AddDays(30);

    private static Listing ListingIn(ListingStatus status)
    {
        var listing = DraftListing();
        switch (status)
        {
            case ListingStatus.Draft:
                break;
            case ListingStatus.Active:
                listing.Publish(ExpiryDate);
                break;
            case ListingStatus.Reserved:
                listing.Publish(ExpiryDate);
                listing.Reserve(Guid.NewGuid(), Now);
                break;
            case ListingStatus.Sold:
                listing.Publish(ExpiryDate);
                var reservation = listing.Reserve(Guid.NewGuid(), Now).Value;
                listing.ConfirmSale(reservation.Id, Now);
                break;
            case ListingStatus.Hidden:
                listing.Publish(ExpiryDate);
                listing.Hide();
                break;
            case ListingStatus.Expired:
                listing.Publish(ExpiryDate);
                listing.Expire(ExpiryDate);
                break;
        }

        listing.Status.Should().Be(status);
        return listing;
    }

    [Fact]
    public void Given_DraftListing_When_Publishing_Then_SetsExpiresAtAndIncrementsVersion()
    {
        var listing = DraftListing();
        listing.ExpiresAt.Should().BeNull();

        var result = listing.Publish(ExpiryDate);

        result.IsSuccess.Should().BeTrue();
        listing.ExpiresAt.Should().Be(ExpiryDate);
        listing.Version.Should().Be(2);
    }

    [Fact]
    public void Given_ActiveListing_When_ExpiringOneSecondBeforeExpiresAt_Then_ReturnsFalseAndNothingChanges()
    {
        var listing = ListingIn(ListingStatus.Active);

        var expired = listing.Expire(ExpiryDate.AddSeconds(-1));

        expired.Should().BeFalse();
        listing.Status.Should().Be(ListingStatus.Active);
        listing.Version.Should().Be(2);
        listing.ExpiresAt.Should().Be(ExpiryDate);
    }

    [Fact]
    public void Given_ActiveListing_When_ExpiringExactlyAtExpiresAt_Then_BecomesExpiredAndIncrementsVersion()
    {
        var listing = ListingIn(ListingStatus.Active);

        var expired = listing.Expire(ExpiryDate);

        expired.Should().BeTrue();
        listing.Status.Should().Be(ListingStatus.Expired);
        listing.Version.Should().Be(3);
        listing.ExpiresAt.Should().Be(ExpiryDate);
    }

    [Theory]
    [InlineData(ListingStatus.Draft)]
    [InlineData(ListingStatus.Reserved)]
    [InlineData(ListingStatus.Sold)]
    [InlineData(ListingStatus.Hidden)]
    [InlineData(ListingStatus.Expired)]
    public void Given_ListingThatIsNotActive_When_ExpiringAfterExpiresAt_Then_ReturnsFalseAndNothingChanges(ListingStatus status)
    {
        var listing = ListingIn(status);
        var versionBefore = listing.Version;

        var expired = listing.Expire(ExpiryDate.AddDays(5));

        expired.Should().BeFalse();
        listing.Status.Should().Be(status);
        listing.Version.Should().Be(versionBefore);
    }

    [Fact]
    public void Given_ExpiredListing_When_ExpiringAgain_Then_ReturnsFalseAndVersionDoesNotChange()
    {
        var listing = ListingIn(ListingStatus.Active);
        listing.Expire(ExpiryDate).Should().BeTrue();

        var second = listing.Expire(ExpiryDate.AddDays(1));

        second.Should().BeFalse();
        listing.Status.Should().Be(ListingStatus.Expired);
        listing.Version.Should().Be(3);
    }

    [Fact]
    public void Given_ExpiredListing_When_Renewing_Then_BecomesActiveWithNewExpiresAtAndIncrementsVersion()
    {
        var listing = ListingIn(ListingStatus.Expired);
        var newExpiresAt = ExpiryDate.AddDays(30);
        var versionBefore = listing.Version;

        var result = listing.Renew(newExpiresAt);

        result.IsSuccess.Should().BeTrue();
        listing.Status.Should().Be(ListingStatus.Active);
        listing.ExpiresAt.Should().Be(newExpiresAt);
        listing.ExpiresAt.Should().NotBe(ExpiryDate);
        listing.Version.Should().Be(versionBefore + 1);
    }

    [Theory]
    [InlineData(ListingStatus.Draft)]
    [InlineData(ListingStatus.Active)]
    [InlineData(ListingStatus.Reserved)]
    [InlineData(ListingStatus.Sold)]
    [InlineData(ListingStatus.Hidden)]
    public void Given_ListingThatIsNotExpired_When_Renewing_Then_ReturnsNotExpiredAndNothingChanges(ListingStatus status)
    {
        var listing = ListingIn(status);
        var versionBefore = listing.Version;
        var expiresAtBefore = listing.ExpiresAt;

        var result = listing.Renew(ExpiryDate.AddDays(30));

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Listing.NotExpired");
        result.Error.Message.Should().Be("Only an expired listing can be renewed.");
        listing.Status.Should().Be(status);
        listing.Version.Should().Be(versionBefore);
        listing.ExpiresAt.Should().Be(expiresAtBefore);
    }

    [Fact]
    public void Given_ActiveListing_When_ReservingWithAgreedPrice_Then_ReservationKeepsAgreedPrice()
    {
        var listing = ActiveListing();
        var buyerId = Guid.NewGuid();

        var result = listing.Reserve(buyerId, Now, Money.Create(18m).Value);

        result.IsSuccess.Should().BeTrue();
        result.Value.AgreedPrice.Should().Be(18m);
        result.Value.PriceFor(listing).Should().Be(18m);
        result.Value.MemberId.Should().Be(buyerId);
        listing.Status.Should().Be(ListingStatus.Reserved);
        listing.Price!.Amount.Should().Be(25m);
    }

    [Fact]
    public void Given_ActiveListing_When_ReservingWithoutAgreedPrice_Then_AgreedPriceIsNull()
    {
        var listing = ActiveListing();

        var result = listing.Reserve(Guid.NewGuid(), Now);

        result.IsSuccess.Should().BeTrue();
        result.Value.AgreedPrice.Should().BeNull();
    }

    [Fact]
    public void Given_DraftListing_When_ReservingWithAgreedPrice_Then_ReturnsNotActiveAndNoReservation()
    {
        var listing = DraftListing();

        var result = listing.Reserve(Guid.NewGuid(), Now, Money.Create(18m).Value);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Listing.NotActive");
        listing.Reservations.Should().BeEmpty();
        listing.Status.Should().Be(ListingStatus.Draft);
    }

    [Fact]
    public void Given_ActiveListing_When_Promoting_Then_SetsPromotedUntilAndBumpsVersion()
    {
        var listing = ActiveListing();
        var versionBefore = listing.Version;
        var promotedUntil = Now.AddDays(7);

        var result = listing.Promote(promotedUntil);

        result.IsSuccess.Should().BeTrue();
        listing.PromotedUntil.Should().Be(promotedUntil);
        listing.Version.Should().Be(versionBefore + 1);
    }

    [Fact]
    public void Given_PromotedListing_When_PromotingAgain_Then_ReplacesPromotedUntil()
    {
        var listing = ActiveListing();
        listing.Promote(Now.AddDays(7));
        var newEnd = Now.AddDays(14);

        var result = listing.Promote(newEnd);

        result.IsSuccess.Should().BeTrue();
        listing.PromotedUntil.Should().Be(newEnd);
    }

    [Fact]
    public void Given_DraftListing_When_Promoting_Then_ReturnsNotActiveAndKeepsNullPromotedUntil()
    {
        var listing = DraftListing();

        var result = listing.Promote(Now.AddDays(7));

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Listing.NotActive");
        result.Error.Message.Should().Be("Only an active listing can be promoted.");
        listing.PromotedUntil.Should().BeNull();
    }

    [Theory]
    [InlineData(ListingStatus.Reserved)]
    [InlineData(ListingStatus.Sold)]
    [InlineData(ListingStatus.Hidden)]
    public void Given_NonActiveListing_When_Promoting_Then_ReturnsNotActive(ListingStatus _)
    {
        var listing = ActiveListing();
        listing.Reserve(Guid.NewGuid(), Now);

        var result = listing.Promote(Now.AddDays(7));

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Listing.NotActive");
        listing.PromotedUntil.Should().BeNull();
    }

    [Fact]
    public void Given_ExpiredListing_When_Promoting_Then_ReturnsNotActive()
    {
        var listing = ActiveListing();
        listing.Expire(Now.AddDays(31));

        var result = listing.Promote(Now.AddDays(7));

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Listing.NotActive");
    }

    [Fact]
    public void Given_NeverPromotedListing_When_CheckingIsPromoted_Then_ReturnsFalse()
    {
        var listing = ActiveListing();

        listing.IsPromotedAt(Now).Should().BeFalse();
    }

    [Fact]
    public void Given_PromotedListing_When_CheckingBeforePromotedUntil_Then_ReturnsTrue()
    {
        var listing = ActiveListing();
        listing.Promote(Now.AddDays(7));

        listing.IsPromotedAt(Now.AddDays(6)).Should().BeTrue();
    }

    [Fact]
    public void Given_PromotedListing_When_CheckingAtPromotedUntil_Then_ReturnsFalse()
    {
        var listing = ActiveListing();
        var promotedUntil = Now.AddDays(7);
        listing.Promote(promotedUntil);

        listing.IsPromotedAt(promotedUntil).Should().BeFalse();
    }

    [Fact]
    public void Given_PromotedListing_When_CheckingAfterPromotedUntil_Then_ReturnsFalse()
    {
        var listing = ActiveListing();
        listing.Promote(Now.AddDays(7));

        listing.IsPromotedAt(Now.AddDays(8)).Should().BeFalse();
    }

    [Fact]
    public void Given_BothPickupPointIdAndCustomPickup_When_Creating_Then_ReturnsTheExactPickupAmbiguousMessage()
    {
        var custom = CustomPickup.Create(47.1585, 27.6014, "Kaufland Marasti").Value;

        var result = Listing.Create(new Listing.NewListing(
            Guid.NewGuid(), "Algebra book", Category.Textbook, Condition.Good, 25m, Now,
            PickupPointId: Guid.NewGuid(), CustomPickup: custom));

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Message.Should().Be("A listing cannot have both a pickup point and a custom pickup.");
    }

    [Fact]
    public void Given_BothPickupPointIdAndCustomPickup_When_Updating_Then_ReturnsTheExactPickupAmbiguousMessage()
    {
        var listing = DraftListing();
        var custom = CustomPickup.Create(47.1585, 27.6014, "Kaufland Marasti").Value;

        var result = listing.UpdateDetails(new Listing.ListingEdits(
            "Algebra book", Category.Textbook, Condition.Good, 25m,
            PickupPointId: Guid.NewGuid(), CustomPickup: custom));

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Message.Should().Be("A listing cannot have both a pickup point and a custom pickup.");
    }

    // Drafts saved without category, condition or price (a draft needs just a title).

    [Fact]
    public void Given_OnlyATitle_When_Creating_Then_ReturnsIncompleteDraft()
    {
        var result = Listing.Create(new Listing.NewListing(Guid.NewGuid(), "Algebra book", null, null, null, Now));

        result.IsSuccess.Should().BeTrue();
        result.Value.Status.Should().Be(ListingStatus.Draft);
        result.Value.Category.Should().BeNull();
        result.Value.Condition.Should().BeNull();
        result.Value.Price.Should().BeNull();
        result.Value.IsComplete.Should().BeFalse();
    }

    [Theory]
    [InlineData(true, true, true, true)]
    [InlineData(false, true, true, false)]
    [InlineData(true, false, true, false)]
    [InlineData(true, true, false, false)]
    public void Given_DraftDetails_When_CheckingIsComplete_Then_IsTrueOnlyWithCategoryConditionAndPrice(
        bool hasCategory, bool hasCondition, bool hasPrice, bool expected)
    {
        var listing = Listing.Create(new Listing.NewListing(Guid.NewGuid(), "Algebra book",
            hasCategory ? Category.Textbook : null,
            hasCondition ? Condition.Good : null,
            hasPrice ? 25m : null,
            Now)).Value;

        listing.IsComplete.Should().Be(expected);
    }

    [Theory]
    [InlineData(false, true, true, "Listing.CategoryRequired", "Category is required to publish the listing.")]
    [InlineData(true, false, true, "Listing.ConditionRequired", "Condition is required to publish the listing.")]
    [InlineData(true, true, false, "Listing.PriceRequired", "Price is required to publish the listing.")]
    [InlineData(false, false, false, "Listing.CategoryRequired", "Category is required to publish the listing.")]
    public void Given_IncompleteDraft_When_Publishing_Then_ReturnsFirstMissingDetailAndStaysDraft(
        bool hasCategory, bool hasCondition, bool hasPrice, string code, string message)
    {
        var listing = Listing.Create(new Listing.NewListing(Guid.NewGuid(), "Algebra book",
            hasCategory ? Category.Textbook : null,
            hasCondition ? Condition.Good : null,
            hasPrice ? 25m : null,
            Now)).Value;

        var result = listing.Publish(Now.AddDays(30));

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be(code);
        result.Error.Message.Should().Be(message);
        listing.Status.Should().Be(ListingStatus.Draft);
        listing.ExpiresAt.Should().BeNull();
        listing.Version.Should().Be(1);
    }

    [Fact]
    public void Given_CompleteDraft_When_ClearingCategoryConditionAndPrice_Then_SavesIncompleteDraft()
    {
        var listing = DraftListing();

        var result = listing.UpdateDetails(new Listing.ListingEdits("Algebra book", null, null, null));

        result.IsSuccess.Should().BeTrue();
        listing.Category.Should().BeNull();
        listing.Condition.Should().BeNull();
        listing.Price.Should().BeNull();
        listing.Version.Should().Be(2);
    }

    [Theory]
    [InlineData(false, true, true, "Listing.CategoryRequired")]
    [InlineData(true, false, true, "Listing.ConditionRequired")]
    [InlineData(true, true, false, "Listing.PriceRequired")]
    public void Given_ActiveListing_When_ClearingADetail_Then_ReturnsRequiredErrorAndChangesNothing(
        bool hasCategory, bool hasCondition, bool hasPrice, string code)
    {
        var listing = ActiveListing();

        var result = listing.UpdateDetails(new Listing.ListingEdits("Other title",
            hasCategory ? Category.Notes : null,
            hasCondition ? Condition.Worn : null,
            hasPrice ? 30m : null));

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(code);
        listing.Title.Should().Be("Algebra book");
        listing.Category.Should().Be(Category.Textbook);
        listing.Condition.Should().Be(Condition.Good);
        listing.Price!.Amount.Should().Be(25m);
        listing.Version.Should().Be(2);
    }
}
