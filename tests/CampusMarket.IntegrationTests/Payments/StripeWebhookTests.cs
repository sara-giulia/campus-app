using System.Net;
using System.Net.Http.Json;
using System.Text;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.Payments;
using CampusMarket.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace CampusMarket.IntegrationTests.Payments;

public sealed class StripeWebhookTests : IntegrationTestBase
{
    private const string Url = "/api/v1/payments/stripe/webhook";
    private const string Signature = "t=1700000000,v1=abc";
    private static readonly Guid SellerId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly DateTimeOffset CreatedAt = new(2026, 10, 1, 9, 0, 0, TimeSpan.Zero);

    private static Listing ActiveListing()
    {
        var listing = Listing.Create(new Listing.NewListing(SellerId, "Manual POO", Category.Textbook, Condition.Good, 50m, CreatedAt)).Value;
        listing.Publish(CreatedAt.AddDays(30));
        return listing;
    }

    private static Payment PendingPayment(Guid listingId, string sessionId) =>
        Payment.Create(listingId, SellerId, sessionId, 1000, "ron", CreatedAt).Value;

    private static StringContent Body(string sessionId, string eventType, bool isPaid)
    {
        var payload = $"{{\"sessionId\":\"{sessionId}\",\"eventType\":\"{eventType}\",\"isPaid\":{(isPaid ? "true" : "false")}}}";
        return new StringContent(payload, Encoding.UTF8, "application/json");
    }

    private static HttpRequestMessage BuildRequest(string sessionId, string eventType, bool isPaid, string? signature = Signature)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, Url) { Content = Body(sessionId, eventType, isPaid) };
        if (signature is not null)
            request.Headers.Add("Stripe-Signature", signature);
        return request;
    }

    [Fact]
    public async Task Given_PaidCheckoutCompleted_When_WebhookArrives_Then_Returns200AndPromotesListing()
    {
        // Arrange
        var listing = ActiveListing();
        var sessionId = "cs_test_paid_123";
        var payment = PendingPayment(listing.Id, sessionId);
        await SeedAsync(listing, payment);

        // Act
        var response = await Client.SendAsync(BuildRequest(sessionId, "checkout.session.completed", true));

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var savedPayment = await QueryDbAsync(db => db.Set<Payment>().AsNoTracking().SingleAsync());
        savedPayment.Status.Should().Be(PaymentStatus.Succeeded);
        savedPayment.CompletedAt.Should().NotBeNull();

        var savedListing = await QueryDbAsync(db => db.Set<Listing>().AsNoTracking().SingleAsync());
        savedListing.PromotedUntil.Should().NotBeNull();
        savedListing.PromotedUntil!.Value.Should().BeAfter(DateTimeOffset.UtcNow.AddDays(6));
        savedListing.PromotedUntil!.Value.Should().BeBefore(DateTimeOffset.UtcNow.AddDays(8));
    }

    [Fact]
    public async Task Given_SignatureMissing_When_WebhookArrives_Then_Returns400AndSavesNothing()
    {
        // Arrange
        var listing = ActiveListing();
        var sessionId = "cs_test_nosig";
        var payment = PendingPayment(listing.Id, sessionId);
        await SeedAsync(listing, payment);

        // Act
        var response = await Client.SendAsync(BuildRequest(sessionId, "checkout.session.completed", true, signature: null));

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem!.Code.Should().Be("Stripe.SignatureMissing");

        var savedPayment = await QueryDbAsync(db => db.Set<Payment>().AsNoTracking().SingleAsync());
        savedPayment.Status.Should().Be(PaymentStatus.Pending);

        var savedListing = await QueryDbAsync(db => db.Set<Listing>().AsNoTracking().SingleAsync());
        savedListing.PromotedUntil.Should().BeNull();
    }

    [Fact]
    public async Task Given_SignatureInvalid_When_WebhookArrives_Then_Returns400()
    {
        // Arrange
        var listing = ActiveListing();
        var sessionId = "cs_test_badsig";
        var payment = PendingPayment(listing.Id, sessionId);
        await SeedAsync(listing, payment);

        // Act
        var response = await Client.SendAsync(BuildRequest(sessionId, "checkout.session.completed", true, signature: "garbage"));

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem!.Code.Should().Be("Stripe.SignatureInvalid");
    }

    [Fact]
    public async Task Given_UnknownSession_When_WebhookArrives_Then_Returns404()
    {
        // Act
        var response = await Client.SendAsync(BuildRequest("cs_test_unknown", "checkout.session.completed", true));

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);

        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem!.Code.Should().Be("Payment.NotFound");
    }

    [Fact]
    public async Task Given_UnpaidCheckoutCompleted_When_WebhookArrives_Then_Returns200AndMarksPaymentFailed()
    {
        // Arrange
        var listing = ActiveListing();
        var sessionId = "cs_test_unpaid";
        var payment = PendingPayment(listing.Id, sessionId);
        await SeedAsync(listing, payment);

        // Act
        var response = await Client.SendAsync(BuildRequest(sessionId, "checkout.session.completed", false));

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var savedPayment = await QueryDbAsync(db => db.Set<Payment>().AsNoTracking().SingleAsync());
        savedPayment.Status.Should().Be(PaymentStatus.Failed);

        var savedListing = await QueryDbAsync(db => db.Set<Listing>().AsNoTracking().SingleAsync());
        savedListing.PromotedUntil.Should().BeNull();
    }

    [Fact]
    public async Task Given_NonCheckoutCompletedEvent_When_WebhookArrives_Then_Returns200AndDoesNothing()
    {
        // Arrange
        var listing = ActiveListing();
        var sessionId = "cs_test_other_event";
        var payment = PendingPayment(listing.Id, sessionId);
        await SeedAsync(listing, payment);

        // Act
        var response = await Client.SendAsync(BuildRequest(sessionId, "payment_intent.created", false));

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var savedPayment = await QueryDbAsync(db => db.Set<Payment>().AsNoTracking().SingleAsync());
        savedPayment.Status.Should().Be(PaymentStatus.Pending);

        var savedListing = await QueryDbAsync(db => db.Set<Listing>().AsNoTracking().SingleAsync());
        savedListing.PromotedUntil.Should().BeNull();
    }
}
