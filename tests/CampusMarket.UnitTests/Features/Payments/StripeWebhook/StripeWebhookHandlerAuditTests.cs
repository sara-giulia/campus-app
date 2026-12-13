using CampusMarket.Api.Common.Payments;
using CampusMarket.Api.Domain.AuditLog;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.Payments;
using CampusMarket.Api.Features.Payments.StripeWebhook;
using CampusMarket.UnitTests.Fakes;
using Microsoft.Extensions.Options;

namespace CampusMarket.UnitTests.Features.Payments.StripeWebhook;

public class StripeWebhookHandlerAuditTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid SellerId = new("11111111-1111-1111-1111-111111111111");
    private const string SessionId = "cs_test_123";

    private sealed record Fakes(
        FakeStripeWebhookVerifier Verifier,
        FakePaymentRepository Payments,
        FakeListingRepository Listings,
        FakeAuditLogRepository AuditLog,
        FakeUnitOfWork UnitOfWork);

    private static Fakes BuildFakes() =>
        new(new FakeStripeWebhookVerifier(), new FakePaymentRepository(), new FakeListingRepository(),
            new FakeAuditLogRepository(), new FakeUnitOfWork());

    private static StripeWebhookHandler BuildHandler(Fakes fakes) =>
        new(fakes.Verifier, fakes.Payments, fakes.Listings, fakes.AuditLog, fakes.UnitOfWork, new FixedTimeProvider(Now),
            Options.Create(new StripeOptions
            {
                SecretKey = "sk_test_abc",
                WebhookSecret = "whsec_abc",
                PromotionDays = 7,
                PromotionAmountMinor = 1000,
                Currency = "ron"
            }));

    private static (Listing Listing, Payment Payment) Seed(Fakes fakes, bool publish = true)
    {
        var listing = Listing.Create(new Listing.NewListing(SellerId, "Algebra book", Category.Textbook, Condition.Good, 25m, Now)).Value;
        if (publish)
            listing.Publish(Now.AddDays(30));
        fakes.Listings.Items[listing.Id] = listing;
        var payment = Payment.Create(listing.Id, SellerId, SessionId, 1000, "ron", Now.AddMinutes(-5)).Value;
        fakes.Payments.Items.Add(payment);
        return (listing, payment);
    }

    private static StripeWebhookCommand Command() => new("{}", "t=1,v1=abc");

    [Fact]
    public async Task Given_PaidSession_When_Handling_Then_RecordsPaymentSucceededAsSystem()
    {
        var fakes = BuildFakes();
        var (listing, payment) = Seed(fakes);
        var handler = BuildHandler(fakes);

        var result = await handler.HandleAsync(Command(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        var entry = fakes.AuditLog.Items.Should().ContainSingle().Subject;
        entry.OccurredAt.Should().Be(Now);
        entry.ActorId.Should().BeNull();
        entry.ActorRole.Should().Be(AuditActorRole.System);
        entry.Action.Should().Be(AuditAction.PaymentSucceeded);
        entry.TargetType.Should().Be(AuditTargetType.Payment);
        entry.TargetId.Should().Be(payment.Id.ToString());
        entry.Details.Should().Be(
            $"listing={listing.Id}; amountMinor=1000; currency=ron; promotedUntil=2026-01-08T10:00:00.0000000+00:00");
    }

    [Fact]
    public async Task Given_PaidSessionReplayed_When_Handling_Then_RecordsOnlyTheFirstTime()
    {
        var fakes = BuildFakes();
        Seed(fakes);
        var handler = BuildHandler(fakes);
        await handler.HandleAsync(Command(), CancellationToken.None);

        var result = await handler.HandleAsync(Command(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(0);
        fakes.AuditLog.Items.Should().ContainSingle().Which.Action.Should().Be(AuditAction.PaymentSucceeded);
    }

    [Fact]
    public async Task Given_UnpaidSession_When_Handling_Then_RecordsPaymentFailed()
    {
        var fakes = BuildFakes();
        var (listing, payment) = Seed(fakes);
        fakes.Verifier.Result = new StripeWebhookEvent("checkout.session.completed", SessionId, false);
        var handler = BuildHandler(fakes);

        var result = await handler.HandleAsync(Command(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        var entry = fakes.AuditLog.Items.Should().ContainSingle().Subject;
        entry.ActorId.Should().BeNull();
        entry.ActorRole.Should().Be(AuditActorRole.System);
        entry.Action.Should().Be(AuditAction.PaymentFailed);
        entry.TargetType.Should().Be(AuditTargetType.Payment);
        entry.TargetId.Should().Be(payment.Id.ToString());
        entry.Details.Should().Be($"listing={listing.Id}; amountMinor=1000; currency=ron");
    }

    [Fact]
    public async Task Given_UnpaidSessionReplayed_When_Handling_Then_RecordsOnlyTheFirstTime()
    {
        var fakes = BuildFakes();
        Seed(fakes);
        fakes.Verifier.Result = new StripeWebhookEvent("checkout.session.completed", SessionId, false);
        var handler = BuildHandler(fakes);
        await handler.HandleAsync(Command(), CancellationToken.None);

        var result = await handler.HandleAsync(Command(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        fakes.AuditLog.Items.Should().ContainSingle().Which.Action.Should().Be(AuditAction.PaymentFailed);
        fakes.UnitOfWork.SaveCount.Should().Be(2);
    }

    [Fact]
    public async Task Given_UnpaidSessionAfterSuccess_When_Handling_Then_RecordsNothingMore()
    {
        var fakes = BuildFakes();
        var (_, payment) = Seed(fakes);
        payment.MarkSucceeded(Now.AddMinutes(-1));
        fakes.Verifier.Result = new StripeWebhookEvent("checkout.session.completed", SessionId, false);
        var handler = BuildHandler(fakes);

        var result = await handler.HandleAsync(Command(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        fakes.AuditLog.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_PaidSessionForListingNoLongerActive_When_Handling_Then_RecordsPromotionNotAppliedWithTheReason()
    {
        var fakes = BuildFakes();
        var (listing, payment) = Seed(fakes, publish: false);
        var handler = BuildHandler(fakes);

        var result = await handler.HandleAsync(Command(), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Listing.NotActive");
        var entry = fakes.AuditLog.Items.Should().ContainSingle().Subject;
        entry.ActorRole.Should().Be(AuditActorRole.System);
        entry.Action.Should().Be(AuditAction.PaymentSucceededPromotionNotApplied);
        entry.TargetId.Should().Be(payment.Id.ToString());
        entry.Details.Should().Be($"listing={listing.Id}; amountMinor=1000; currency=ron; reason=Listing.NotActive");
    }

    [Fact]
    public async Task Given_InvalidSignature_When_Handling_Then_RecordsNothing()
    {
        var fakes = BuildFakes();
        Seed(fakes);
        fakes.Verifier.Result = Result<StripeWebhookEvent>.Failure(
            Error.Validation("Payment.InvalidSignature", "The Stripe signature is not valid."));
        var handler = BuildHandler(fakes);

        var result = await handler.HandleAsync(Command(), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        fakes.AuditLog.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_OtherEventType_When_Handling_Then_RecordsNothing()
    {
        var fakes = BuildFakes();
        Seed(fakes);
        fakes.Verifier.Result = new StripeWebhookEvent("payment_intent.created", SessionId, true);
        var handler = BuildHandler(fakes);

        var result = await handler.HandleAsync(Command(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        fakes.AuditLog.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_UnknownSession_When_Handling_Then_RecordsNothing()
    {
        var fakes = BuildFakes();
        fakes.Verifier.Result = new StripeWebhookEvent("checkout.session.completed", "cs_test_unknown", true);
        var handler = BuildHandler(fakes);

        var result = await handler.HandleAsync(Command(), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Payment.NotFound");
        fakes.AuditLog.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_PaidSessionForDeletedListing_When_Handling_Then_RecordsNothing()
    {
        var fakes = BuildFakes();
        var (listing, _) = Seed(fakes);
        fakes.Listings.Items.Remove(listing.Id);
        var handler = BuildHandler(fakes);

        var result = await handler.HandleAsync(Command(), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Listing.NotFound");
        fakes.AuditLog.Items.Should().BeEmpty();
    }
}
