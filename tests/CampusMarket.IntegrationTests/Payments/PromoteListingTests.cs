using System.Net;
using System.Net.Http.Json;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.Payments;
using CampusMarket.Api.Features.Payments.PromoteListing;
using CampusMarket.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace CampusMarket.IntegrationTests.Payments;

public sealed class PromoteListingTests : IntegrationTestBase
{
    private static readonly Guid SellerId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid OtherStudentId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly DateTimeOffset CreatedAt = new(2026, 10, 1, 9, 0, 0, TimeSpan.Zero);

    private static Listing ActiveListing()
    {
        var listing = Listing.Create(new Listing.NewListing(SellerId, "Manual POO", Category.Textbook, Condition.Good, 50m, CreatedAt)).Value;
        listing.Publish(CreatedAt.AddDays(30));
        return listing;
    }

    [Fact]
    public async Task Given_ActiveListing_When_SellerPromotes_Then_Returns200WithCheckoutUrlAndSavesPendingPayment()
    {
        // Arrange
        var listing = ActiveListing();
        await SeedAsync(listing);
        AuthenticateAs(SellerId);

        // Act
        var response = await Client.PostAsync($"/api/v1/listings/{listing.Id}/promote", content: null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<PromoteListingResponse>(Json);
        body!.SessionId.Should().StartWith("cs_test_");
        body.Url.Should().StartWith("https://checkout.stripe.test/pay/");

        var payment = await QueryDbAsync(db => db.Set<Payment>().AsNoTracking().SingleAsync());
        payment.ListingId.Should().Be(listing.Id);
        payment.MemberId.Should().Be(SellerId);
        payment.SessionId.Should().Be(body.SessionId);
        payment.AmountMinor.Should().Be(1000);
        payment.Currency.Should().Be("ron");
        payment.Status.Should().Be(PaymentStatus.Pending);
        payment.CompletedAt.Should().BeNull();

        var saved = await QueryDbAsync(db => db.Set<Listing>().AsNoTracking().SingleAsync());
        saved.PromotedUntil.Should().BeNull();
    }

    [Fact]
    public async Task Given_UnknownListing_When_Promoting_Then_Returns404AndSavesNothing()
    {
        // Arrange
        var listing = ActiveListing();
        await SeedAsync(listing);
        var unknownId = Guid.NewGuid();
        AuthenticateAs(SellerId);

        // Act
        var response = await Client.PostAsync($"/api/v1/listings/{unknownId}/promote", content: null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);

        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem!.Code.Should().Be("Listing.NotFound");
        var payments = await QueryDbAsync(db => db.Set<Payment>().CountAsync());
        payments.Should().Be(0);
    }

    [Fact]
    public async Task Given_AnotherStudent_When_Promoting_Then_Returns403AndSavesNothing()
    {
        // Arrange
        var listing = ActiveListing();
        await SeedAsync(listing);
        AuthenticateAs(OtherStudentId);

        // Act
        var response = await Client.PostAsync($"/api/v1/listings/{listing.Id}/promote", content: null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem!.Code.Should().Be("Listing.NotOwner");
        var payments = await QueryDbAsync(db => db.Set<Payment>().CountAsync());
        payments.Should().Be(0);
    }

    [Fact]
    public async Task Given_DraftListing_When_SellerPromotes_Then_Returns400AndSavesNothing()
    {
        // Arrange
        var draft = Listing.Create(new Listing.NewListing(SellerId, "Manual POO", Category.Textbook, Condition.Good, 50m, CreatedAt)).Value;
        await SeedAsync(draft);
        AuthenticateAs(SellerId);

        // Act
        var response = await Client.PostAsync($"/api/v1/listings/{draft.Id}/promote", content: null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem!.Code.Should().Be("Listing.NotActive");
        var payments = await QueryDbAsync(db => db.Set<Payment>().CountAsync());
        payments.Should().Be(0);
    }

    [Fact]
    public async Task Given_NoToken_When_Promoting_Then_Returns401AndSavesNothing()
    {
        // Arrange
        var listing = ActiveListing();
        await SeedAsync(listing);

        // Act
        var response = await Client.PostAsync($"/api/v1/listings/{listing.Id}/promote", content: null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var payments = await QueryDbAsync(db => db.Set<Payment>().CountAsync());
        payments.Should().Be(0);
    }
}
