using CampusMarket.Api.Common.Payments;
using CampusMarket.Api.Domain.AuditLog;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Features.Payments.PromoteListing;
using CampusMarket.UnitTests.Fakes;
using Microsoft.Extensions.Options;

namespace CampusMarket.UnitTests.Features.Payments.PromoteListing;

public class PromoteListingHandlerAuditTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid SellerId = new("11111111-1111-1111-1111-111111111111");
    private static readonly Guid OtherMemberId = new("22222222-2222-2222-2222-222222222222");
    private static readonly Guid UnknownListingId = new("44444444-4444-4444-4444-444444444444");

    private static StripeOptions Options(string secretKey = "sk_test_abc", string currency = "ron") => new()
    {
        SecretKey = secretKey,
        WebhookSecret = "whsec_abc",
        PromotionDays = 7,
        PromotionAmountMinor = 1000,
        Currency = currency
    };

    private static Listing SeedListing(FakeListingRepository listings, bool publish = true)
    {
        var listing = Listing.Create(new Listing.NewListing(SellerId, "Algebra book", Category.Textbook, Condition.Good, 25m, Now)).Value;
        if (publish)
            listing.Publish(Now.AddDays(30));
        listings.Items[listing.Id] = listing;
        return listing;
    }

    private static PromoteListingHandler BuildHandler(
        FakeListingRepository listings, FakePaymentRepository payments, FakeAuditLogRepository auditLog,
        StripeOptions? options = null) =>
        new(listings, payments, new FakeStripeCheckoutSessionCreator(), auditLog, new FakeUnitOfWork(),
            new FixedTimeProvider(Now), Microsoft.Extensions.Options.Options.Create(options ?? Options()));

    [Fact]
    public async Task Given_SellerPromotesActiveListing_When_Handling_Then_RecordsCheckoutStartedOnThePayment()
    {
        var listings = new FakeListingRepository();
        var listing = SeedListing(listings);
        var payments = new FakePaymentRepository();
        var auditLog = new FakeAuditLogRepository();
        var handler = BuildHandler(listings, payments, auditLog);

        var result = await handler.HandleAsync(new PromoteListingCommand(listing.Id, SellerId), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        var payment = payments.Items.Should().ContainSingle().Subject;
        var entry = auditLog.Items.Should().ContainSingle().Subject;
        entry.OccurredAt.Should().Be(Now);
        entry.ActorId.Should().Be(SellerId);
        entry.ActorRole.Should().Be(AuditActorRole.Member);
        entry.Action.Should().Be(AuditAction.PromotionCheckoutStarted);
        entry.TargetType.Should().Be(AuditTargetType.Payment);
        entry.TargetId.Should().Be(payment.Id.ToString());
        entry.Details.Should().Be($"listing={listing.Id}; amountMinor=1000; currency=ron");
        entry.Details.Should().NotContain("cs_test_123");
    }

    [Fact]
    public async Task Given_StripeNotConfigured_When_Handling_Then_RecordsNothing()
    {
        var listings = new FakeListingRepository();
        var listing = SeedListing(listings);
        var auditLog = new FakeAuditLogRepository();
        var handler = BuildHandler(listings, new FakePaymentRepository(), auditLog, Options(secretKey: ""));

        var result = await handler.HandleAsync(new PromoteListingCommand(listing.Id, SellerId), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Payment.StripeNotConfigured");
        auditLog.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_UnknownListing_When_Handling_Then_RecordsNothing()
    {
        var auditLog = new FakeAuditLogRepository();
        var handler = BuildHandler(new FakeListingRepository(), new FakePaymentRepository(), auditLog);

        var result = await handler.HandleAsync(new PromoteListingCommand(UnknownListingId, SellerId), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Listing.NotFound");
        auditLog.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_AnotherMember_When_Handling_Then_RecordsNothing()
    {
        var listings = new FakeListingRepository();
        var listing = SeedListing(listings);
        var auditLog = new FakeAuditLogRepository();
        var handler = BuildHandler(listings, new FakePaymentRepository(), auditLog);

        var result = await handler.HandleAsync(new PromoteListingCommand(listing.Id, OtherMemberId), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Listing.NotOwner");
        auditLog.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_DraftListing_When_Handling_Then_RecordsNothing()
    {
        var listings = new FakeListingRepository();
        var listing = SeedListing(listings, publish: false);
        var auditLog = new FakeAuditLogRepository();
        var handler = BuildHandler(listings, new FakePaymentRepository(), auditLog);

        var result = await handler.HandleAsync(new PromoteListingCommand(listing.Id, SellerId), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Listing.NotActive");
        auditLog.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_InvalidCurrency_When_Handling_Then_RecordsNothing()
    {
        var listings = new FakeListingRepository();
        var listing = SeedListing(listings);
        var auditLog = new FakeAuditLogRepository();
        var handler = BuildHandler(listings, new FakePaymentRepository(), auditLog, Options(currency: "ro"));

        var result = await handler.HandleAsync(new PromoteListingCommand(listing.Id, SellerId), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Payment.CurrencyInvalid");
        auditLog.Items.Should().BeEmpty();
    }
}
