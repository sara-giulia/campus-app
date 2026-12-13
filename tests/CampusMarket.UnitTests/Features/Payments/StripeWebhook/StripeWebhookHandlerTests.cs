using CampusMarket.Api.Common.Payments;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.Payments;
using CampusMarket.Api.Features.Payments.StripeWebhook;
using CampusMarket.UnitTests.Fakes;
using Microsoft.Extensions.Options;

namespace CampusMarket.UnitTests.Features.Payments.StripeWebhook;

public class StripeWebhookHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid SellerId = new("11111111-1111-1111-1111-111111111111");
    private const string SessionId = "cs_test_123";
    private const string Payload = "{}";
    private const string Signature = "t=1,v1=abc";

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

    private static Payment PendingPayment(Guid listingId, string sessionId) =>
        Payment.Create(listingId, SellerId, sessionId, 1000, "ron", Now).Value;

    private static StripeWebhookHandler BuildHandler(
        FakeStripeWebhookVerifier verifier,
        FakePaymentRepository payments,
        FakeListingRepository listings,
        FakeUnitOfWork unitOfWork,
        StripeOptions? options = null) =>
        new(verifier, payments, listings, new FakeAuditLogRepository(), unitOfWork, new FixedTimeProvider(Now),
            Options.Create(options ?? DefaultOptions()));

    [Fact]
    public async Task Given_PaidCheckoutSessionCompleted_When_Handling_Then_PromotesListingAndSavesPayment()
    {
        var listing = ActiveListing();
        var payment = PendingPayment(listing.Id, SessionId);
        var listings = new FakeListingRepository();
        listings.Items[listing.Id] = listing;
        var payments = new FakePaymentRepository();
        payments.Items.Add(payment);
        var verifier = new FakeStripeWebhookVerifier();
        var unitOfWork = new FakeUnitOfWork();
        var handler = BuildHandler(verifier, payments, listings, unitOfWork);

        var result = await handler.HandleAsync(new StripeWebhookCommand(Payload, Signature), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(1);
        verifier.CallCount.Should().Be(1);
        verifier.LastPayload.Should().Be(Payload);
        verifier.LastSignature.Should().Be(Signature);
        payment.Status.Should().Be(PaymentStatus.Succeeded);
        payment.CompletedAt.Should().Be(Now);
        listing.PromotedUntil.Should().Be(Now.AddDays(7));
        unitOfWork.SaveCount.Should().Be(1);
    }

    [Fact]
    public async Task Given_SignatureMissing_When_Handling_Then_ReturnsValidationErrorAndDoesNothing()
    {
        var listings = new FakeListingRepository();
        var payments = new FakePaymentRepository();
        var verifier = new FakeStripeWebhookVerifier
        {
            Result = Result<StripeWebhookEvent>.Failure(
                Error.Validation("Stripe.SignatureInvalid", "Stripe-Signature header is not valid."))
        };
        var unitOfWork = new FakeUnitOfWork();
        var handler = BuildHandler(verifier, payments, listings, unitOfWork);

        var result = await handler.HandleAsync(new StripeWebhookCommand(Payload, null), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Stripe.SignatureInvalid");
        unitOfWork.SaveCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_EventTypeIsNotCheckoutCompleted_When_Handling_Then_ReturnsZeroAndDoesNothing()
    {
        var listing = ActiveListing();
        var payment = PendingPayment(listing.Id, SessionId);
        var listings = new FakeListingRepository();
        listings.Items[listing.Id] = listing;
        var payments = new FakePaymentRepository();
        payments.Items.Add(payment);
        var verifier = new FakeStripeWebhookVerifier
        {
            Result = new StripeWebhookEvent("payment_intent.created", SessionId, false)
        };
        var unitOfWork = new FakeUnitOfWork();
        var handler = BuildHandler(verifier, payments, listings, unitOfWork);

        var result = await handler.HandleAsync(new StripeWebhookCommand(Payload, Signature), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(0);
        payment.Status.Should().Be(PaymentStatus.Pending);
        listing.PromotedUntil.Should().BeNull();
        unitOfWork.SaveCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_PaymentNotFound_When_Handling_Then_ReturnsNotFoundAndDoesNothing()
    {
        var listings = new FakeListingRepository();
        var payments = new FakePaymentRepository();
        var verifier = new FakeStripeWebhookVerifier
        {
            Result = new StripeWebhookEvent("checkout.session.completed", "cs_test_unknown", true)
        };
        var unitOfWork = new FakeUnitOfWork();
        var handler = BuildHandler(verifier, payments, listings, unitOfWork);

        var result = await handler.HandleAsync(new StripeWebhookCommand(Payload, Signature), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.NotFound);
        result.Error.Code.Should().Be("Payment.NotFound");
        result.Error.Message.Should().Be("Payment for session 'cs_test_unknown' was not found.");
        unitOfWork.SaveCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_UnpaidCheckoutSessionCompleted_When_Handling_Then_MarksPaymentFailedAndReturnsZero()
    {
        var listing = ActiveListing();
        var payment = PendingPayment(listing.Id, SessionId);
        var listings = new FakeListingRepository();
        listings.Items[listing.Id] = listing;
        var payments = new FakePaymentRepository();
        payments.Items.Add(payment);
        var verifier = new FakeStripeWebhookVerifier
        {
            Result = new StripeWebhookEvent("checkout.session.completed", SessionId, false)
        };
        var unitOfWork = new FakeUnitOfWork();
        var handler = BuildHandler(verifier, payments, listings, unitOfWork);

        var result = await handler.HandleAsync(new StripeWebhookCommand(Payload, Signature), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(0);
        payment.Status.Should().Be(PaymentStatus.Failed);
        payment.CompletedAt.Should().Be(Now);
        listing.PromotedUntil.Should().BeNull();
        unitOfWork.SaveCount.Should().Be(1);
    }

    [Fact]
    public async Task Given_PaymentAlreadySucceeded_When_WebhookReplayed_Then_ReturnsZeroAndDoesNothing()
    {
        var listing = ActiveListing();
        var payment = PendingPayment(listing.Id, SessionId);
        payment.MarkSucceeded(Now.AddMinutes(-5));
        var listings = new FakeListingRepository();
        listings.Items[listing.Id] = listing;
        var payments = new FakePaymentRepository();
        payments.Items.Add(payment);
        var verifier = new FakeStripeWebhookVerifier();
        var unitOfWork = new FakeUnitOfWork();
        var handler = BuildHandler(verifier, payments, listings, unitOfWork);

        var result = await handler.HandleAsync(new StripeWebhookCommand(Payload, Signature), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(0);
        payment.Status.Should().Be(PaymentStatus.Succeeded);
        payment.CompletedAt.Should().Be(Now.AddMinutes(-5));
        listing.PromotedUntil.Should().BeNull();
        unitOfWork.SaveCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_ListingDeletedBeforeWebhook_When_Handling_Then_SavesPaymentAndReturnsNotFound()
    {
        var payment = PendingPayment(Guid.NewGuid(), SessionId);
        var listings = new FakeListingRepository();
        var payments = new FakePaymentRepository();
        payments.Items.Add(payment);
        var verifier = new FakeStripeWebhookVerifier();
        var unitOfWork = new FakeUnitOfWork();
        var handler = BuildHandler(verifier, payments, listings, unitOfWork);

        var result = await handler.HandleAsync(new StripeWebhookCommand(Payload, Signature), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.NotFound);
        result.Error.Code.Should().Be("Listing.NotFound");
        result.Error.Message.Should().Be($"Listing '{payment.ListingId}' was not found.");
        payment.Status.Should().Be(PaymentStatus.Succeeded);
        payment.CompletedAt.Should().Be(Now);
        unitOfWork.SaveCount.Should().Be(1);
    }

    [Fact]
    public async Task Given_ListingNoLongerActive_When_Handling_Then_SavesPaymentAndReturnsPromoteFailure()
    {
        var listing = ActiveListing();
        listing.Reserve(Guid.NewGuid(), Now);
        var payment = PendingPayment(listing.Id, SessionId);
        var listings = new FakeListingRepository();
        listings.Items[listing.Id] = listing;
        var payments = new FakePaymentRepository();
        payments.Items.Add(payment);
        var verifier = new FakeStripeWebhookVerifier();
        var unitOfWork = new FakeUnitOfWork();
        var handler = BuildHandler(verifier, payments, listings, unitOfWork);

        var result = await handler.HandleAsync(new StripeWebhookCommand(Payload, Signature), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Listing.NotActive");
        result.Error.Message.Should().Be("Only an active listing can be promoted.");
        payment.Status.Should().Be(PaymentStatus.Succeeded);
        listing.PromotedUntil.Should().BeNull();
        unitOfWork.SaveCount.Should().Be(1);
    }

    [Fact]
    public async Task Given_DifferentPromotionDays_When_Handling_Then_UsesConfiguredDuration()
    {
        var listing = ActiveListing();
        var payment = PendingPayment(listing.Id, SessionId);
        var listings = new FakeListingRepository();
        listings.Items[listing.Id] = listing;
        var payments = new FakePaymentRepository();
        payments.Items.Add(payment);
        var verifier = new FakeStripeWebhookVerifier();
        var unitOfWork = new FakeUnitOfWork();
        var options = DefaultOptions();
        options.PromotionDays = 14;
        var handler = BuildHandler(verifier, payments, listings, unitOfWork, options);

        var result = await handler.HandleAsync(new StripeWebhookCommand(Payload, Signature), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        listing.PromotedUntil.Should().Be(Now.AddDays(14));
    }

    [Fact]
    public async Task Given_PaidCheckoutSessionCompleted_When_Handling_Then_UpdatesTheListingOnce()
    {
        var listing = ActiveListing();
        var payment = PendingPayment(listing.Id, SessionId);
        var listings = new FakeListingRepository();
        listings.Items[listing.Id] = listing;
        var payments = new FakePaymentRepository();
        payments.Items.Add(payment);
        var handler = BuildHandler(new FakeStripeWebhookVerifier(), payments, listings, new FakeUnitOfWork());

        var result = await handler.HandleAsync(new StripeWebhookCommand(Payload, Signature), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        listings.UpdateCount.Should().Be(1);
    }
}
