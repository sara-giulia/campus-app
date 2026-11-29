using System.Net;
using System.Net.Http.Json;
using CampusMarket.Api.Domain.Payments;
using CampusMarket.Api.Features.Payments.ListPayments;
using CampusMarket.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace CampusMarket.IntegrationTests.Payments;

public sealed class ListPaymentsTests : IntegrationTestBase
{
    private const string Url = "/api/v1/admin/payments";
    private static readonly Guid OtherStudentId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid AdminId = Guid.Parse("33333333-3333-3333-3333-333333333333");
    private static readonly Guid ListingId = Guid.Parse("44444444-4444-4444-4444-444444444444");
    private static readonly Guid MemberId = Guid.Parse("55555555-5555-5555-5555-555555555555");
    private static readonly DateTimeOffset CreatedAt = new(2026, 10, 1, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Given_NoPayments_When_AdminLists_Then_Returns200WithEmptyBody()
    {
        // Arrange
        AuthenticateAs(AdminId, "Admin");

        // Act
        var response = await Client.GetAsync(Url);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<ListPaymentsResponse>(Json);
        body!.Count.Should().Be(0);
        body.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_TwoPayments_When_AdminLists_Then_Returns200WithNewestFirst()
    {
        // Arrange
        var older = Payment.Create(ListingId, MemberId, "cs_test_older", 1000, "ron", CreatedAt).Value;
        var newer = Payment.Create(ListingId, MemberId, "cs_test_newer", 2000, "ron", CreatedAt.AddHours(1)).Value;
        newer.MarkSucceeded(CreatedAt.AddHours(1).AddMinutes(1));
        await SeedAsync(older, newer);
        AuthenticateAs(AdminId, "Admin");

        // Act
        var response = await Client.GetAsync(Url);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<ListPaymentsResponse>(Json);
        body!.Count.Should().Be(2);
        body.Items.Select(i => i.SessionId).Should().Equal("cs_test_newer", "cs_test_older");
        body.Items[0].Status.Should().Be(PaymentStatus.Succeeded);
        body.Items[0].AmountMinor.Should().Be(2000);
        body.Items[0].Currency.Should().Be("ron");
        body.Items[1].Status.Should().Be(PaymentStatus.Pending);

        var count = await QueryDbAsync(db => db.Set<Payment>().CountAsync());
        count.Should().Be(2);
    }

    [Fact]
    public async Task Given_Student_When_ListingPayments_Then_Returns403()
    {
        // Arrange
        var payment = Payment.Create(ListingId, MemberId, "cs_test_abc", 1000, "ron", CreatedAt).Value;
        await SeedAsync(payment);
        AuthenticateAs(OtherStudentId);

        // Act
        var response = await Client.GetAsync(Url);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var count = await QueryDbAsync(db => db.Set<Payment>().CountAsync());
        count.Should().Be(1);
    }

    [Fact]
    public async Task Given_NoToken_When_ListingPayments_Then_Returns401()
    {
        // Arrange
        var payment = Payment.Create(ListingId, MemberId, "cs_test_abc", 1000, "ron", CreatedAt).Value;
        await SeedAsync(payment);

        // Act
        var response = await Client.GetAsync(Url);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }
}
