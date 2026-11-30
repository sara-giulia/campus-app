using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.PickupPoints;
using CampusMarket.Api.Domain.TrainingExamples;
using CampusMarket.Api.Features.Listings;
using CampusMarket.Api.Features.Listings.UpdateListing;
using CampusMarket.UnitTests.Fakes;

namespace CampusMarket.UnitTests.Features.Listings.UpdateListing;

public class UpdateListingHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid OwnerId = new("11111111-1111-1111-1111-111111111111");
    private static readonly Guid OtherMemberId = new("22222222-2222-2222-2222-222222222222");
    private static readonly Guid AdminId = new("33333333-3333-3333-3333-333333333333");

    private static Listing BuildListing()
    {
        return Listing.Create(OwnerId, "Algebra book", Category.Textbook, Condition.Good, 25m, Now).Value;
    }

    [Fact]
    public async Task Given_ExistingListing_When_HandlingValidCommand_Then_UpdatesEntityAndSavesOnce()
    {
        var listing = BuildListing();
        var repository = new FakeListingRepository();
        repository.Items[listing.Id] = listing;
        var unitOfWork = new FakeUnitOfWork();
        var handler = new UpdateListingHandler(repository, unitOfWork, new FakeCategoryRepository(), new FakePickupPointRepository(), new FakeTrainingExampleRepository(), new FixedTimeProvider(Now));
        var command = new UpdateListingCommand(listing.Id, listing.SellerId, false, "Linear algebra", Category.Textbook, Condition.New, 30m);

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(listing.Id);
        listing.Title.Should().Be("Linear algebra");
        listing.Condition.Should().Be(Condition.New);
        listing.Price.Amount.Should().Be(30m);
        listing.Version.Should().Be(2);
        unitOfWork.SaveCount.Should().Be(1);
        repository.UpdateCount.Should().Be(1);
    }

    [Fact]
    public async Task Given_UnknownId_When_Handling_Then_ReturnsNotFoundAndDoesNotSave()
    {
        var repository = new FakeListingRepository();
        var unitOfWork = new FakeUnitOfWork();
        var handler = new UpdateListingHandler(repository, unitOfWork, new FakeCategoryRepository(), new FakePickupPointRepository(), new FakeTrainingExampleRepository(), new FixedTimeProvider(Now));
        var unknownId = Guid.NewGuid();
        var command = new UpdateListingCommand(unknownId, Guid.NewGuid(), false, "Linear algebra", Category.Textbook, Condition.New, 30m);

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.NotFound);
        result.Error.Code.Should().Be("Listing.NotFound");
        result.Error.Message.Should().Be($"Listing '{unknownId}' was not found.");
        unitOfWork.SaveCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_ExistingListing_When_HandlingWithInvalidData_Then_ReturnsValidationErrorAndDoesNotSave()
    {
        var listing = BuildListing();
        var repository = new FakeListingRepository();
        repository.Items[listing.Id] = listing;
        var unitOfWork = new FakeUnitOfWork();
        var handler = new UpdateListingHandler(repository, unitOfWork, new FakeCategoryRepository(), new FakePickupPointRepository(), new FakeTrainingExampleRepository(), new FixedTimeProvider(Now));
        var command = new UpdateListingCommand(listing.Id, listing.SellerId, false, " ", Category.Textbook, Condition.New, 30m);

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Listing.TitleEmpty");
        result.Error.Message.Should().Be("Title must not be empty.");
        unitOfWork.SaveCount.Should().Be(0);
        listing.Title.Should().Be("Algebra book");
        listing.Version.Should().Be(1);
    }

    [Fact]
    public async Task Given_ListingOfAnotherMember_When_NonAdminUpdates_Then_ReturnsForbiddenAndDoesNotSave()
    {
        var listing = BuildListing();
        var repository = new FakeListingRepository();
        repository.Items[listing.Id] = listing;
        var unitOfWork = new FakeUnitOfWork();
        var handler = new UpdateListingHandler(repository, unitOfWork, new FakeCategoryRepository(), new FakePickupPointRepository(), new FakeTrainingExampleRepository(), new FixedTimeProvider(Now));
        var command = new UpdateListingCommand(listing.Id, OtherMemberId, false, "Linear algebra", Category.Textbook, Condition.New, 30m);

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        result.Error.Code.Should().Be("Listing.NotOwner");
        result.Error.Message.Should().Be("Only the seller or an Admin can change this listing.");
        repository.Items.Should().ContainKey(listing.Id);
        listing.Title.Should().Be("Algebra book");
        listing.Condition.Should().Be(Condition.Good);
        listing.Price.Amount.Should().Be(25m);
        listing.Version.Should().Be(1);
        unitOfWork.SaveCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_ListingOfAnotherMember_When_AdminUpdates_Then_UpdatesEntityAndSavesOnce()
    {
        var listing = BuildListing();
        var repository = new FakeListingRepository();
        repository.Items[listing.Id] = listing;
        var unitOfWork = new FakeUnitOfWork();
        var handler = new UpdateListingHandler(repository, unitOfWork, new FakeCategoryRepository(), new FakePickupPointRepository(), new FakeTrainingExampleRepository(), new FixedTimeProvider(Now));
        var command = new UpdateListingCommand(listing.Id, AdminId, true, "Linear algebra", Category.Textbook, Condition.New, 30m);

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(listing.Id);
        listing.Title.Should().Be("Linear algebra");
        listing.Condition.Should().Be(Condition.New);
        listing.Price.Amount.Should().Be(30m);
        listing.Version.Should().Be(2);
        unitOfWork.SaveCount.Should().Be(1);
    }

    [Fact]
    public async Task Given_CommandWithDescription_When_Handling_Then_PassesDescriptionToListingTrimmed()
    {
        var listing = BuildListing();
        var repository = new FakeListingRepository();
        repository.Items[listing.Id] = listing;
        var unitOfWork = new FakeUnitOfWork();
        var handler = new UpdateListingHandler(repository, unitOfWork, new FakeCategoryRepository(), new FakePickupPointRepository(), new FakeTrainingExampleRepository(), new FixedTimeProvider(Now));
        var command = new UpdateListingCommand(
            listing.Id, listing.SellerId, false,
            "Linear algebra", Category.Textbook, Condition.New, 30m, "  Second edition.  ");

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        listing.Description.Should().Be("Second edition.");
        unitOfWork.SaveCount.Should().Be(1);
    }

    [Fact]
    public async Task Given_CommandWithoutDescription_When_Handling_Then_DescriptionIsNull()
    {
        var listing = BuildListing();
        var repository = new FakeListingRepository();
        repository.Items[listing.Id] = listing;
        var unitOfWork = new FakeUnitOfWork();
        var handler = new UpdateListingHandler(repository, unitOfWork, new FakeCategoryRepository(), new FakePickupPointRepository(), new FakeTrainingExampleRepository(), new FixedTimeProvider(Now));
        var command = new UpdateListingCommand(
            listing.Id, listing.SellerId, false,
            "Linear algebra", Category.Textbook, Condition.New, 30m);

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        listing.Description.Should().BeNull();
    }

    [Fact]
    public async Task Given_DescriptionTooLong_When_Handling_Then_ReturnsValidationErrorAndDoesNotSave()
    {
        var listing = BuildListing();
        var repository = new FakeListingRepository();
        repository.Items[listing.Id] = listing;
        var unitOfWork = new FakeUnitOfWork();
        var handler = new UpdateListingHandler(repository, unitOfWork, new FakeCategoryRepository(), new FakePickupPointRepository(), new FakeTrainingExampleRepository(), new FixedTimeProvider(Now));
        var description = new string('a', 1001);
        var command = new UpdateListingCommand(
            listing.Id, listing.SellerId, false,
            "Linear algebra", Category.Textbook, Condition.New, 30m, description);

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Listing.DescriptionTooLong");
        result.Error.Message.Should().Be("Description must have at most 1000 characters.");
        unitOfWork.SaveCount.Should().Be(0);
        listing.Title.Should().Be("Algebra book");
        listing.Description.Should().BeNull();
        listing.Version.Should().Be(1);
    }

    [Fact]
    public async Task Given_UnknownId_When_NonOwnerNonAdminUpdates_Then_ReturnsNotFoundNotForbidden()
    {
        var repository = new FakeListingRepository();
        var unitOfWork = new FakeUnitOfWork();
        var handler = new UpdateListingHandler(repository, unitOfWork, new FakeCategoryRepository(), new FakePickupPointRepository(), new FakeTrainingExampleRepository(), new FixedTimeProvider(Now));
        var unknownId = Guid.NewGuid();
        var command = new UpdateListingCommand(unknownId, OtherMemberId, false, "Linear algebra", Category.Textbook, Condition.New, 30m);

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.NotFound);
        result.Error.Code.Should().Be("Listing.NotFound");
        result.Error.Message.Should().Be($"Listing '{unknownId}' was not found.");
        unitOfWork.SaveCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_InactiveTargetCategory_When_MovingListingIntoIt_Then_ReturnsCategoryInactiveAndDoesNotSave()
    {
        var listing = BuildListing();
        var repository = new FakeListingRepository();
        repository.Items[listing.Id] = listing;
        var unitOfWork = new FakeUnitOfWork();
        var categories = new FakeCategoryRepository();
        categories.Deactivate(Category.Notes);
        var handler = new UpdateListingHandler(repository, unitOfWork, categories, new FakePickupPointRepository(), new FakeTrainingExampleRepository(), new FixedTimeProvider(Now));
        var command = new UpdateListingCommand(listing.Id, OwnerId, false, "Linear algebra", Category.Notes, Condition.New, 30m);

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Listing.CategoryInactive");
        result.Error.Message.Should().Be("The category 'Notes' is not active, a listing cannot be put in it.");
        listing.Title.Should().Be("Algebra book");
        listing.Category.Should().Be(Category.Textbook);
        listing.Condition.Should().Be(Condition.Good);
        listing.Price.Amount.Should().Be(25m);
        listing.Version.Should().Be(1);
        repository.UpdateCount.Should().Be(0);
        unitOfWork.SaveCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_ActiveTargetCategory_When_MovingListingIntoIt_Then_UpdatesCategoryAndSavesOnce()
    {
        var listing = BuildListing();
        var repository = new FakeListingRepository();
        repository.Items[listing.Id] = listing;
        var unitOfWork = new FakeUnitOfWork();
        var categories = new FakeCategoryRepository();
        categories.Deactivate(Category.Textbook);
        var handler = new UpdateListingHandler(repository, unitOfWork, categories, new FakePickupPointRepository(), new FakeTrainingExampleRepository(), new FixedTimeProvider(Now));
        var command = new UpdateListingCommand(listing.Id, OwnerId, false, "Linear algebra", Category.Notes, Condition.New, 30m);

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(listing.Id);
        listing.Category.Should().Be(Category.Notes);
        listing.Version.Should().Be(2);
        repository.UpdateCount.Should().Be(1);
        unitOfWork.SaveCount.Should().Be(1);
    }

    [Fact]
    public async Task Given_ListingAlreadyInInactiveCategory_When_EditingWithoutChangingCategory_Then_UpdatesAndSavesOnce()
    {
        var listing = BuildListing();
        var repository = new FakeListingRepository();
        repository.Items[listing.Id] = listing;
        var unitOfWork = new FakeUnitOfWork();
        var categories = new FakeCategoryRepository();
        categories.Deactivate(Category.Textbook);
        var handler = new UpdateListingHandler(repository, unitOfWork, categories, new FakePickupPointRepository(), new FakeTrainingExampleRepository(), new FixedTimeProvider(Now));
        var command = new UpdateListingCommand(listing.Id, OwnerId, false, "Linear algebra", Category.Textbook, Condition.New, 30m);

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(listing.Id);
        listing.Title.Should().Be("Linear algebra");
        listing.Category.Should().Be(Category.Textbook);
        listing.Condition.Should().Be(Condition.New);
        listing.Price.Amount.Should().Be(30m);
        listing.Version.Should().Be(2);
        repository.UpdateCount.Should().Be(1);
        unitOfWork.SaveCount.Should().Be(1);
    }

    [Fact]
    public async Task Given_UndefinedTargetCategory_When_MovingListingIntoIt_Then_ReturnsCategoryInvalidAndDoesNotSave()
    {
        var listing = BuildListing();
        var repository = new FakeListingRepository();
        repository.Items[listing.Id] = listing;
        var unitOfWork = new FakeUnitOfWork();
        var handler = new UpdateListingHandler(repository, unitOfWork, new FakeCategoryRepository(), new FakePickupPointRepository(), new FakeTrainingExampleRepository(), new FixedTimeProvider(Now));
        var command = new UpdateListingCommand(listing.Id, OwnerId, false, "Linear algebra", (Category)99, Condition.New, 30m);

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Listing.CategoryInvalid");
        result.Error.Message.Should().Be("Unknown category.");
        listing.Category.Should().Be(Category.Textbook);
        listing.Version.Should().Be(1);
        repository.UpdateCount.Should().Be(0);
        unitOfWork.SaveCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_NullCategory_When_Handling_Then_ReturnsCategoryRequiredAndDoesNotSave()
    {
        var listing = BuildListing();
        var repository = new FakeListingRepository();
        repository.Items[listing.Id] = listing;
        var unitOfWork = new FakeUnitOfWork();
        var handler = new UpdateListingHandler(repository, unitOfWork, new FakeCategoryRepository(), new FakePickupPointRepository(), new FakeTrainingExampleRepository(), new FixedTimeProvider(Now));
        var command = new UpdateListingCommand(listing.Id, OwnerId, false, "Linear algebra", null, Condition.New, 30m);

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Listing.CategoryRequired");
        result.Error.Message.Should().Be("Category is required.");
        listing.Title.Should().Be("Algebra book");
        listing.Version.Should().Be(1);
        repository.AddCount.Should().Be(0);
        repository.UpdateCount.Should().Be(0);
        unitOfWork.SaveCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_NullCondition_When_Handling_Then_ReturnsConditionRequiredAndDoesNotSave()
    {
        var listing = BuildListing();
        var repository = new FakeListingRepository();
        repository.Items[listing.Id] = listing;
        var unitOfWork = new FakeUnitOfWork();
        var handler = new UpdateListingHandler(repository, unitOfWork, new FakeCategoryRepository(), new FakePickupPointRepository(), new FakeTrainingExampleRepository(), new FixedTimeProvider(Now));
        var command = new UpdateListingCommand(listing.Id, OwnerId, false, "Linear algebra", Category.Textbook, null, 30m);

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Listing.ConditionRequired");
        result.Error.Message.Should().Be("Condition is required.");
        listing.Title.Should().Be("Algebra book");
        listing.Version.Should().Be(1);
        repository.AddCount.Should().Be(0);
        repository.UpdateCount.Should().Be(0);
        unitOfWork.SaveCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_NoSuggestedCategory_When_OwnerUpdates_Then_SucceedsWithoutTrainingExample()
    {
        var listing = BuildListing();
        var repository = new FakeListingRepository();
        repository.Items[listing.Id] = listing;
        var examples = new FakeTrainingExampleRepository();
        var unitOfWork = new FakeUnitOfWork();
        var handler = new UpdateListingHandler(repository, unitOfWork, new FakeCategoryRepository(), new FakePickupPointRepository(), examples, new FixedTimeProvider(Now));
        var command = new UpdateListingCommand(listing.Id, OwnerId, false, "Algebra book", Category.Notes, Condition.Good, 25m);

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        listing.Category.Should().Be(Category.Notes);
        examples.Items.Should().BeEmpty();
        unitOfWork.SaveCount.Should().Be(1);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("Books")]
    [InlineData("3")]
    public async Task Given_InvalidSuggestedCategory_When_OwnerUpdates_Then_SucceedsWithoutTrainingExample(string suggested)
    {
        var listing = BuildListing();
        var repository = new FakeListingRepository();
        repository.Items[listing.Id] = listing;
        var examples = new FakeTrainingExampleRepository();
        var unitOfWork = new FakeUnitOfWork();
        var handler = new UpdateListingHandler(repository, unitOfWork, new FakeCategoryRepository(), new FakePickupPointRepository(), examples, new FixedTimeProvider(Now));
        var command = new UpdateListingCommand(listing.Id, OwnerId, false, "Algebra book", Category.Notes, Condition.Good, 25m, null, suggested);

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        examples.Items.Should().BeEmpty();
        unitOfWork.SaveCount.Should().Be(1);
    }

    [Theory]
    [InlineData("Notes")]
    [InlineData("notes")]
    public async Task Given_SuggestedCategorySameAsChosen_When_OwnerUpdates_Then_SucceedsWithoutTrainingExample(string suggested)
    {
        var listing = BuildListing();
        var repository = new FakeListingRepository();
        repository.Items[listing.Id] = listing;
        var examples = new FakeTrainingExampleRepository();
        var unitOfWork = new FakeUnitOfWork();
        var handler = new UpdateListingHandler(repository, unitOfWork, new FakeCategoryRepository(), new FakePickupPointRepository(), examples, new FixedTimeProvider(Now));
        var command = new UpdateListingCommand(listing.Id, OwnerId, false, "Algebra book", Category.Notes, Condition.Good, 25m, null, suggested);

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        examples.Items.Should().BeEmpty();
        unitOfWork.SaveCount.Should().Be(1);
    }

    [Fact]
    public async Task Given_SuggestedCategoryDifferentFromChosen_When_OwnerUpdates_Then_AddsOneCategoryExampleWithChosenCategory()
    {
        var listing = BuildListing();
        var repository = new FakeListingRepository();
        repository.Items[listing.Id] = listing;
        var examples = new FakeTrainingExampleRepository();
        var unitOfWork = new FakeUnitOfWork();
        var handler = new UpdateListingHandler(repository, unitOfWork, new FakeCategoryRepository(), new FakePickupPointRepository(), examples, new FixedTimeProvider(Now));
        var command = new UpdateListingCommand(listing.Id, OwnerId, false, "Lab goggles", Category.LabEquipment, Condition.Good, 25m, "Never used", "Electronics");

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        examples.Items.Should().ContainSingle();
        examples.AddCount.Should().Be(1);
        var example = examples.Items[0];
        example.ListingId.Should().Be(listing.Id);
        example.Kind.Should().Be(TrainingExampleKind.Category);
        example.Label.Should().Be("LabEquipment");
        example.Source.Should().Be(TrainingExampleSource.SellerChoice);
        example.Title.Should().Be("Lab goggles");
        example.Description.Should().Be("Never used");
        example.CreatedBy.Should().Be(OwnerId);
        example.CreatedAt.Should().Be(Now);
        example.UpdatedAt.Should().BeNull();
        repository.UpdateCount.Should().Be(1);
        unitOfWork.SaveCount.Should().Be(1);
    }

    [Fact]
    public async Task Given_AdminWithDifferentSuggestion_When_Updating_Then_SucceedsWithoutTrainingExample()
    {
        var listing = BuildListing();
        var repository = new FakeListingRepository();
        repository.Items[listing.Id] = listing;
        var examples = new FakeTrainingExampleRepository();
        var unitOfWork = new FakeUnitOfWork();
        var handler = new UpdateListingHandler(repository, unitOfWork, new FakeCategoryRepository(), new FakePickupPointRepository(), examples, new FixedTimeProvider(Now));
        var command = new UpdateListingCommand(listing.Id, AdminId, true, "Algebra book", Category.Notes, Condition.Good, 25m, null, "Textbook");

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        listing.Category.Should().Be(Category.Notes);
        examples.Items.Should().BeEmpty();
        unitOfWork.SaveCount.Should().Be(1);
    }

    [Fact]
    public async Task Given_AdminWithExistingCategoryExample_When_Updating_Then_ExampleIsNotRelabelled()
    {
        var listing = BuildListing();
        var repository = new FakeListingRepository();
        repository.Items[listing.Id] = listing;
        var examples = new FakeTrainingExampleRepository();
        var existing = TrainingExample.ForCategoryChoice(listing, "Notes", OwnerId, Now.AddDays(-1)).Value;
        examples.Items.Add(existing);
        var handler = new UpdateListingHandler(repository, new FakeUnitOfWork(), new FakeCategoryRepository(), new FakePickupPointRepository(), examples, new FixedTimeProvider(Now));
        var command = new UpdateListingCommand(listing.Id, AdminId, true, "Algebra book", Category.Electronics, Condition.Good, 25m, null, "Notes");

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        examples.Items.Should().ContainSingle();
        existing.Label.Should().Be("Textbook");
        existing.CreatedBy.Should().Be(OwnerId);
        existing.UpdatedAt.Should().BeNull();
    }

    [Fact]
    public async Task Given_ExistingCategoryExample_When_OwnerEditsAgain_Then_RelabelsExampleWithoutDuplicate()
    {
        var listing = BuildListing();
        var repository = new FakeListingRepository();
        repository.Items[listing.Id] = listing;
        var examples = new FakeTrainingExampleRepository();
        var clock = new MovableTimeProvider(Now);
        var unitOfWork = new FakeUnitOfWork();
        var handler = new UpdateListingHandler(repository, unitOfWork, new FakeCategoryRepository(), new FakePickupPointRepository(), examples, clock);
        var first = new UpdateListingCommand(listing.Id, OwnerId, false, "Algebra book", Category.Notes, Condition.Good, 25m, null, "Textbook");
        await handler.HandleAsync(first, CancellationToken.None);
        var example = examples.Items.Single();
        clock.Now = Now.AddHours(2);
        var second = new UpdateListingCommand(listing.Id, OwnerId, false, "Calculus notes", Category.Other, Condition.Good, 25m, null, "Textbook");

        var result = await handler.HandleAsync(second, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        examples.Items.Should().ContainSingle().Which.Should().BeSameAs(example);
        examples.AddCount.Should().Be(1);
        example.Label.Should().Be("Other");
        example.Title.Should().Be("Calculus notes");
        example.CreatedAt.Should().Be(Now);
        example.UpdatedAt.Should().Be(Now.AddHours(2));
        unitOfWork.SaveCount.Should().Be(2);
    }

    [Fact]
    public async Task Given_ExistingCategoryExample_When_OwnerEditsWithSuggestionSameAsChosen_Then_ExampleKeepsLabelWithoutDuplicate()
    {
        var listing = BuildListing();
        var repository = new FakeListingRepository();
        repository.Items[listing.Id] = listing;
        var examples = new FakeTrainingExampleRepository();
        var existing = TrainingExample.ForCategoryChoice(listing, "Notes", OwnerId, Now.AddDays(-1)).Value;
        examples.Items.Add(existing);
        var unitOfWork = new FakeUnitOfWork();
        var handler = new UpdateListingHandler(repository, unitOfWork, new FakeCategoryRepository(), new FakePickupPointRepository(), examples, new FixedTimeProvider(Now));
        var command = new UpdateListingCommand(listing.Id, OwnerId, false, "Algebra book", Category.Electronics, Condition.Good, 25m, null, "Electronics");

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        examples.Items.Should().ContainSingle();
        examples.AddCount.Should().Be(0);
        existing.Label.Should().Be("Textbook");
        existing.UpdatedAt.Should().BeNull();
        unitOfWork.SaveCount.Should().Be(1);
    }

    [Fact]
    public async Task Given_InvalidDetailsWithDifferentSuggestion_When_OwnerUpdates_Then_AddsNoTrainingExample()
    {
        var listing = BuildListing();
        var repository = new FakeListingRepository();
        repository.Items[listing.Id] = listing;
        var examples = new FakeTrainingExampleRepository();
        var unitOfWork = new FakeUnitOfWork();
        var handler = new UpdateListingHandler(repository, unitOfWork, new FakeCategoryRepository(), new FakePickupPointRepository(), examples, new FixedTimeProvider(Now));
        var command = new UpdateListingCommand(listing.Id, OwnerId, false, " ", Category.Notes, Condition.Good, 25m, null, "Textbook");

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Listing.TitleEmpty");
        examples.Items.Should().BeEmpty();
        unitOfWork.SaveCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_PickupPointIdChangedToActive_When_Handling_Then_UpdatesListingWithNewPickupPointId()
    {
        var listing = BuildListing();
        var repository = new FakeListingRepository();
        repository.Items[listing.Id] = listing;
        var unitOfWork = new FakeUnitOfWork();
        var pickupPoints = new FakePickupPointRepository();
        var newPickupPointId = pickupPoints.Seed();
        var handler = new UpdateListingHandler(repository, unitOfWork, new FakeCategoryRepository(), pickupPoints, new FakeTrainingExampleRepository(), new FixedTimeProvider(Now));
        var command = new UpdateListingCommand(listing.Id, OwnerId, false, "Algebra book", Category.Textbook, Condition.Good, 25m, PickupPointId: newPickupPointId);

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        listing.PickupPointId.Should().Be(newPickupPointId);
        repository.UpdateCount.Should().Be(1);
        unitOfWork.SaveCount.Should().Be(1);
    }

    [Fact]
    public async Task Given_ListingWithPickupPoint_When_HandlingWithNullPickupPointId_Then_ClearsPickupPointIdWithoutLookup()
    {
        var pickupPoints = new FakePickupPointRepository();
        var oldPickupPointId = pickupPoints.Seed();
        var listing = Listing.Create(OwnerId, "Algebra book", Category.Textbook, Condition.Good, 25m, Now, pickupPointId: oldPickupPointId).Value;
        var repository = new FakeListingRepository();
        repository.Items[listing.Id] = listing;
        var unitOfWork = new FakeUnitOfWork();
        var handler = new UpdateListingHandler(repository, unitOfWork, new FakeCategoryRepository(), pickupPoints, new FakeTrainingExampleRepository(), new FixedTimeProvider(Now));
        var command = new UpdateListingCommand(listing.Id, OwnerId, false, "Algebra book", Category.Textbook, Condition.Good, 25m, PickupPointId: null);

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        listing.PickupPointId.Should().BeNull();
        unitOfWork.SaveCount.Should().Be(1);
    }

    [Fact]
    public async Task Given_PickupPointIdEqualToCurrentInactive_When_Handling_Then_SucceedsAndKeepsPickupPointId()
    {
        var pickupPoints = new FakePickupPointRepository();
        var existingPickupPointId = pickupPoints.Seed(name: "Old Dorm", isActive: false);
        var listing = Listing.Create(OwnerId, "Algebra book", Category.Textbook, Condition.Good, 25m, Now, pickupPointId: existingPickupPointId).Value;
        var repository = new FakeListingRepository();
        repository.Items[listing.Id] = listing;
        var unitOfWork = new FakeUnitOfWork();
        var handler = new UpdateListingHandler(repository, unitOfWork, new FakeCategoryRepository(), pickupPoints, new FakeTrainingExampleRepository(), new FixedTimeProvider(Now));
        var command = new UpdateListingCommand(listing.Id, OwnerId, false, "Updated title", Category.Textbook, Condition.Good, 25m, PickupPointId: existingPickupPointId);

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        listing.PickupPointId.Should().Be(existingPickupPointId);
        listing.Title.Should().Be("Updated title");
        unitOfWork.SaveCount.Should().Be(1);
    }

    [Fact]
    public async Task Given_UnknownPickupPointId_When_Handling_Then_ReturnsNotFoundAndChangesNothing()
    {
        var listing = BuildListing();
        var repository = new FakeListingRepository();
        repository.Items[listing.Id] = listing;
        var originalVersion = listing.Version;
        var unitOfWork = new FakeUnitOfWork();
        var handler = new UpdateListingHandler(repository, unitOfWork, new FakeCategoryRepository(), new FakePickupPointRepository(), new FakeTrainingExampleRepository(), new FixedTimeProvider(Now));
        var unknownPickupPointId = new Guid("99999999-9999-9999-9999-999999999999");
        var command = new UpdateListingCommand(listing.Id, OwnerId, false, "Algebra book", Category.Textbook, Condition.Good, 25m, PickupPointId: unknownPickupPointId);

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.NotFound);
        result.Error.Code.Should().Be("PickupPoint.NotFound");
        result.Error.Message.Should().Be($"Pickup point '{unknownPickupPointId}' was not found.");
        listing.PickupPointId.Should().BeNull();
        listing.Version.Should().Be(originalVersion);
        repository.UpdateCount.Should().Be(0);
        unitOfWork.SaveCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_InactivePickupPointIdDifferentFromCurrent_When_Handling_Then_ReturnsInactiveAndChangesNothing()
    {
        var listing = BuildListing();
        var repository = new FakeListingRepository();
        repository.Items[listing.Id] = listing;
        var originalVersion = listing.Version;
        var unitOfWork = new FakeUnitOfWork();
        var pickupPoints = new FakePickupPointRepository();
        var inactivePickupPointId = pickupPoints.Seed(name: "Old Dorm", isActive: false);
        var handler = new UpdateListingHandler(repository, unitOfWork, new FakeCategoryRepository(), pickupPoints, new FakeTrainingExampleRepository(), new FixedTimeProvider(Now));
        var command = new UpdateListingCommand(listing.Id, OwnerId, false, "Algebra book", Category.Textbook, Condition.Good, 25m, PickupPointId: inactivePickupPointId);

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("PickupPoint.Inactive");
        result.Error.Message.Should().Be("The pickup point 'Old Dorm' is not active, a listing cannot be put in it.");
        listing.PickupPointId.Should().BeNull();
        listing.Version.Should().Be(originalVersion);
        repository.UpdateCount.Should().Be(0);
        unitOfWork.SaveCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_InactiveCategoryAndInactivePickupPoint_When_Handling_Then_ReturnsCategoryInactiveFirst()
    {
        var listing = BuildListing();
        var repository = new FakeListingRepository();
        repository.Items[listing.Id] = listing;
        var unitOfWork = new FakeUnitOfWork();
        var categories = new FakeCategoryRepository();
        categories.Deactivate(Category.Notes);
        var pickupPoints = new FakePickupPointRepository();
        var inactivePickupPointId = pickupPoints.Seed(name: "Old Dorm", isActive: false);
        var handler = new UpdateListingHandler(repository, unitOfWork, categories, pickupPoints, new FakeTrainingExampleRepository(), new FixedTimeProvider(Now));
        var command = new UpdateListingCommand(listing.Id, OwnerId, false, "Notes", Category.Notes, Condition.Good, 25m, PickupPointId: inactivePickupPointId);

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Listing.CategoryInactive");
        repository.UpdateCount.Should().Be(0);
        unitOfWork.SaveCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_ValidCustomPickup_When_Handling_Then_SetsCustomPickupAndSavesOnce()
    {
        var listing = BuildListing();
        var repository = new FakeListingRepository();
        repository.Items[listing.Id] = listing;
        var unitOfWork = new FakeUnitOfWork();
        var handler = new UpdateListingHandler(repository, unitOfWork, new FakeCategoryRepository(), new FakePickupPointRepository(), new FakeTrainingExampleRepository(), new FixedTimeProvider(Now));
        var command = new UpdateListingCommand(listing.Id, OwnerId, false, "Algebra book", Category.Textbook, Condition.Good, 25m,
            CustomPickup: new CustomPickupDto(47.1585, 27.6014, "Kaufland Marasti"));

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        listing.CustomPickup.Should().NotBeNull();
        listing.CustomPickup!.Label.Should().Be("Kaufland Marasti");
        listing.PickupPointId.Should().BeNull();
        repository.UpdateCount.Should().Be(1);
        unitOfWork.SaveCount.Should().Be(1);
    }

    [Fact]
    public async Task Given_InvalidCustomPickup_When_Handling_Then_ReturnsValidationErrorAndChangesNothing()
    {
        var listing = BuildListing();
        var repository = new FakeListingRepository();
        repository.Items[listing.Id] = listing;
        var unitOfWork = new FakeUnitOfWork();
        var handler = new UpdateListingHandler(repository, unitOfWork, new FakeCategoryRepository(), new FakePickupPointRepository(), new FakeTrainingExampleRepository(), new FixedTimeProvider(Now));
        var command = new UpdateListingCommand(listing.Id, OwnerId, false, "Algebra book", Category.Textbook, Condition.Good, 25m,
            CustomPickup: new CustomPickupDto(0, 0, ""));

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("CustomPickup.LabelEmpty");
        listing.CustomPickup.Should().BeNull();
        repository.UpdateCount.Should().Be(0);
        unitOfWork.SaveCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_BothPickupPointIdAndCustomPickup_When_Handling_Then_ReturnsPickupAmbiguousAndChangesNothing()
    {
        var listing = BuildListing();
        var repository = new FakeListingRepository();
        repository.Items[listing.Id] = listing;
        var unitOfWork = new FakeUnitOfWork();
        var pickupPoints = new FakePickupPointRepository();
        var pickupPointId = pickupPoints.Seed();
        var handler = new UpdateListingHandler(repository, unitOfWork, new FakeCategoryRepository(), pickupPoints, new FakeTrainingExampleRepository(), new FixedTimeProvider(Now));
        var command = new UpdateListingCommand(listing.Id, OwnerId, false, "Algebra book", Category.Textbook, Condition.Good, 25m,
            PickupPointId: pickupPointId,
            CustomPickup: new CustomPickupDto(47.1585, 27.6014, "Kaufland Marasti"));

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Listing.PickupAmbiguous");
        listing.PickupPointId.Should().BeNull();
        listing.CustomPickup.Should().BeNull();
        repository.UpdateCount.Should().Be(0);
        unitOfWork.SaveCount.Should().Be(0);
    }
}
