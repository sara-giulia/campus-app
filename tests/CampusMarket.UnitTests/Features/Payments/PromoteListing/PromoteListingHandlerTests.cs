using CampusMarket.Api.Common.Payments;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.Payments;
using CampusMarket.Api.Features.Payments.PromoteListing;
using CampusMarket.UnitTests.Fakes;
using Microsoft.Extensions.Options;

namespace CampusMarket.UnitTests.Features.Payments.PromoteListing;

public class PromoteListingHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid SellerId = new("11111111-1111-1111-1111-111111111111");
    private static readonly Guid OtherMemberId = new("22222222-2222-2222-2222-222222222222");

    private static StripeOptions DefaultOptions() => new()
    {
        SecretKey = "sk_test_abc",
        WebhookSecret = "whsec_abc",
        PromotionDays = 7,
        PromotionAmountMinor = 1000,
        Currency = "ron"
    };

    private static Listing ActiveListing()
    {
        var listing = Listing.Create(new Listing.NewListing(SellerId, "Algebra book", Category.Textbook, Condition.Good, 25m, Now)).Value;
        listing.Publish(Now.AddDays(30));
        return listing;
    }

    private static PromoteListingHandler BuildHandler(
        FakeListingRepository listings,
        FakePaymentRepository payments,
        FakeStripeCheckoutSessionCreator stripe,
        FakeUnitOfWork unitOfWork,
        StripeOptions? options = null) =>
        new(listings, payments, stripe, new FakeAuditLogRepository(), unitOfWork, new FixedTimeProvider(Now),
            Options.Create(options ?? DefaultOptions()));

    [Fact]
    public async Task Given_ActiveListing_When_SellerPromotes_Then_CreatesCheckoutAndPendingPaymentAndSavesOnce()
    {
        var listing = ActiveListing();
        var listings = new FakeListingRepository();
        listings.Items[listing.Id] = listing;
        var payments = new FakePaymentRepository();
        var stripe = new FakeStripeCheckoutSessionCreator();
        var unitOfWork = new FakeUnitOfWork();
        var handler = BuildHandler(listings, payments, stripe, unitOfWork);

        var result = await handler.HandleAsync(new PromoteListingCommand(listing.Id, SellerId), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.SessionId.Should().Be("cs_test_123");
        result.Value.Url.Should().Be("https://checkout.stripe.com/pay/cs_test_123");
        stripe.CallCount.Should().Be(1);
        stripe.LastListingId.Should().Be(listing.Id);
        stripe.LastMemberId.Should().Be(SellerId);
        stripe.LastListingTitle.Should().Be("Algebra book");
        payments.Items.Should().ContainSingle();
        payments.Items[0].ListingId.Should().Be(listing.Id);
        payments.Items[0].MemberId.Should().Be(SellerId);
        payments.Items[0].SessionId.Should().Be("cs_test_123");
        payments.Items[0].AmountMinor.Should().Be(1000);
        payments.Items[0].Currency.Should().Be("ron");
        payments.Items[0].Status.Should().Be(PaymentStatus.Pending);
        payments.Items[0].CreatedAt.Should().Be(Now);
        unitOfWork.SaveCount.Should().Be(1);
        listing.PromotedUntil.Should().BeNull();
    }

    [Fact]
    public async Task Given_StripeSecretKeyMissing_When_Promoting_Then_ReturnsNotConfiguredAndDoesNothing()
    {
        var listing = ActiveListing();
        var listings = new FakeListingRepository();
        listings.Items[listing.Id] = listing;
        var payments = new FakePaymentRepository();
        var stripe = new FakeStripeCheckoutSessionCreator();
        var unitOfWork = new FakeUnitOfWork();
        var options = DefaultOptions();
        options.SecretKey = "";
        var handler = BuildHandler(listings, payments, stripe, unitOfWork, options);

        var result = await handler.HandleAsync(new PromoteListingCommand(listing.Id, SellerId), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Payment.StripeNotConfigured");
        result.Error.Message.Should().Be("Stripe is not configured on this environment.");
        stripe.CallCount.Should().Be(0);
        payments.Items.Should().BeEmpty();
        unitOfWork.SaveCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_UnknownListing_When_Promoting_Then_ReturnsNotFoundAndDoesNothing()
    {
        var listings = new FakeListingRepository();
        var payments = new FakePaymentRepository();
        var stripe = new FakeStripeCheckoutSessionCreator();
        var unitOfWork = new FakeUnitOfWork();
        var unknownId = Guid.NewGuid();
        var handler = BuildHandler(listings, payments, stripe, unitOfWork);

        var result = await handler.HandleAsync(new PromoteListingCommand(unknownId, SellerId), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.NotFound);
        result.Error.Code.Should().Be("Listing.NotFound");
        result.Error.Message.Should().Be($"Listing '{unknownId}' was not found.");
        stripe.CallCount.Should().Be(0);
        payments.Items.Should().BeEmpty();
        unitOfWork.SaveCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_ActiveListing_When_NonOwnerPromotes_Then_ReturnsForbiddenAndDoesNothing()
    {
        var listing = ActiveListing();
        var listings = new FakeListingRepository();
        listings.Items[listing.Id] = listing;
        var payments = new FakePaymentRepository();
        var stripe = new FakeStripeCheckoutSessionCreator();
        var unitOfWork = new FakeUnitOfWork();
        var handler = BuildHandler(listings, payments, stripe, unitOfWork);

        var result = await handler.HandleAsync(new PromoteListingCommand(listing.Id, OtherMemberId), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        result.Error.Code.Should().Be("Listing.NotOwner");
        result.Error.Message.Should().Be("Only the seller can promote this listing.");
        stripe.CallCount.Should().Be(0);
        payments.Items.Should().BeEmpty();
        unitOfWork.SaveCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_DraftListing_When_SellerPromotes_Then_ReturnsNotActiveAndDoesNothing()
    {
        var listing = Listing.Create(new Listing.NewListing(SellerId, "Algebra book", Category.Textbook, Condition.Good, 25m, Now)).Value;
        var listings = new FakeListingRepository();
        listings.Items[listing.Id] = listing;
        var payments = new FakePaymentRepository();
        var stripe = new FakeStripeCheckoutSessionCreator();
        var unitOfWork = new FakeUnitOfWork();
        var handler = BuildHandler(listings, payments, stripe, unitOfWork);

        var result = await handler.HandleAsync(new PromoteListingCommand(listing.Id, SellerId), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Listing.NotActive");
        result.Error.Message.Should().Be("Only an active listing can be promoted.");
        stripe.CallCount.Should().Be(0);
        payments.Items.Should().BeEmpty();
        unitOfWork.SaveCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_ReservedListing_When_SellerPromotes_Then_ReturnsNotActive()
    {
        var listing = ActiveListing();
        listing.Reserve(Guid.NewGuid(), Now);
        var listings = new FakeListingRepository();
        listings.Items[listing.Id] = listing;
        var payments = new FakePaymentRepository();
        var stripe = new FakeStripeCheckoutSessionCreator();
        var unitOfWork = new FakeUnitOfWork();
        var handler = BuildHandler(listings, payments, stripe, unitOfWork);

        var result = await handler.HandleAsync(new PromoteListingCommand(listing.Id, SellerId), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Listing.NotActive");
        stripe.CallCount.Should().Be(0);
        payments.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_StripeReturnsEmptySessionId_When_Promoting_Then_ReturnsPaymentValidationError()
    {
        var listing = ActiveListing();
        var listings = new FakeListingRepository();
        listings.Items[listing.Id] = listing;
        var payments = new FakePaymentRepository();
        var stripe = new FakeStripeCheckoutSessionCreator
        {
            Result = new StripeCheckoutSessionResult("", "https://x")
        };
        var unitOfWork = new FakeUnitOfWork();
        var handler = BuildHandler(listings, payments, stripe, unitOfWork);

        var result = await handler.HandleAsync(new PromoteListingCommand(listing.Id, SellerId), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Payment.SessionEmpty");
        payments.Items.Should().BeEmpty();
        unitOfWork.SaveCount.Should().Be(0);
    }
}
