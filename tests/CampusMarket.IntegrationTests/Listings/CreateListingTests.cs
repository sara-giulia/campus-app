using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.PickupPoints;
using CampusMarket.Api.Domain.TrainingExamples;
using CampusMarket.Api.Features.Listings;
using CampusMarket.Api.Features.Listings.CreateListing;
using CampusMarket.Api.Features.Listings.GetListingById;
using CampusMarket.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace CampusMarket.IntegrationTests.Listings;

public sealed class CreateListingTests : IntegrationTestBase
{
    private static readonly Guid SellerId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly DateTimeOffset CreatedAt = new(2026, 10, 1, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Given_ValidListing_When_CreatingListing_Then_Returns201AndSavesListing()
    {
        // Arrange
        AuthenticateAs(SellerId);
        var request = new CreateListingRequest(
            Title: "  Manual POO  ",
            Category: Category.Textbook,
            Condition: Condition.Good,
            Price: 50m);

        // Act
        var response = await Client.PostAsJsonAsync("/api/v1/listings", request, Json);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);

        var body = await response.Content.ReadFromJsonAsync<CreateListingResponse>(Json);
        body!.Title.Should().Be("Manual POO");
        body.SellerId.Should().Be(SellerId);
        body.Category.Should().Be(Category.Textbook);
        body.Condition.Should().Be(Condition.Good);
        body.Price.Should().Be(50m);
        body.Status.Should().Be(ListingStatus.Draft);
        body.Version.Should().Be(1);
        response.Headers.Location!.ToString().Should().EndWith($"/api/v1/listings/{body.Id}");

        var saved = await QueryDbAsync(db => db.Set<Listing>().AsNoTracking().SingleAsync());
        saved.Id.Should().Be(body.Id);
        saved.SellerId.Should().Be(SellerId);
        saved.Title.Should().Be("Manual POO");
        saved.Category.Should().Be(Category.Textbook);
        saved.Condition.Should().Be(Condition.Good);
        saved.Price!.Amount.Should().Be(50m);
        saved.Status.Should().Be(ListingStatus.Draft);
        saved.Version.Should().Be(1);
    }

    [Fact]
    public async Task Given_EmptyTitle_When_CreatingListing_Then_Returns400ValidationProblemAndSavesNothing()
    {
        // Arrange
        AuthenticateAs(SellerId);
        var request = new CreateListingRequest("", Category.Textbook, Condition.Good, 50m);

        // Act
        var response = await Client.PostAsJsonAsync("/api/v1/listings", request, Json);

        // Assert: ValidationFilter catches the blank title at the API edge, before the handler, and
        // answers with a ProblemDetails whose errors dictionary names the field (RFC 9457 + VP shape).
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        document.RootElement.GetProperty("status").GetInt32().Should().Be(400);
        document.RootElement.GetProperty("code").GetString().Should().Be("Request.Invalid");
        document.RootElement.GetProperty("errors").TryGetProperty("title", out _).Should().BeTrue();

        var count = await QueryDbAsync(db => db.Set<Listing>().CountAsync());
        count.Should().Be(0);
    }

    [Fact]
    public async Task Given_PriceAboveMaximum_When_CreatingListing_Then_Returns400AndSavesNothing()
    {
        // Arrange
        AuthenticateAs(SellerId);
        var request = new CreateListingRequest("Manual POO", Category.Textbook, Condition.Good, 200000m);

        // Act
        var response = await Client.PostAsJsonAsync("/api/v1/listings", request, Json);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem!.Code.Should().Be("Money.TooHigh");
        problem.Detail.Should().Be("Price must be at most 100000 lei.");

        var count = await QueryDbAsync(db => db.Set<Listing>().CountAsync());
        count.Should().Be(0);
    }

    [Fact]
    public async Task Given_Description_When_CreatingListing_Then_Returns201WithDescriptionAndGetReturnsIt()
    {
        // Arrange
        AuthenticateAs(SellerId);
        var request = new CreateListingRequest(
            Title: "Manual POO",
            Category: Category.Textbook,
            Condition: Condition.Good,
            Price: 50m,
            Description: "Looks almost new, no highlights.");

        // Act
        var response = await Client.PostAsJsonAsync("/api/v1/listings", request, Json);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);

        var body = await response.Content.ReadFromJsonAsync<CreateListingResponse>(Json);
        body!.Description.Should().Be("Looks almost new, no highlights.");

        var getResponse = await Client.GetAsync($"/api/v1/listings/{body.Id}");
        getResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var getBody = await getResponse.Content.ReadFromJsonAsync<GetListingByIdResponse>(Json);
        getBody!.Description.Should().Be("Looks almost new, no highlights.");

        var saved = await QueryDbAsync(db => db.Set<Listing>().AsNoTracking().SingleAsync());
        saved.Description.Should().Be("Looks almost new, no highlights.");
    }

    [Fact]
    public async Task Given_NoDescription_When_CreatingListing_Then_Returns201WithNullDescription()
    {
        // Arrange
        AuthenticateAs(SellerId);
        var request = new CreateListingRequest("Manual POO", Category.Textbook, Condition.Good, 50m);

        // Act
        var response = await Client.PostAsJsonAsync("/api/v1/listings", request, Json);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);

        var body = await response.Content.ReadFromJsonAsync<CreateListingResponse>(Json);
        body!.Description.Should().BeNull();

        var saved = await QueryDbAsync(db => db.Set<Listing>().AsNoTracking().SingleAsync());
        saved.Description.Should().BeNull();
    }

    [Fact]
    public async Task Given_DescriptionTooLong_When_CreatingListing_Then_Returns400ValidationProblemAndSavesNothing()
    {
        // Arrange
        AuthenticateAs(SellerId);
        var description = new string('a', 1001);
        var request = new CreateListingRequest(
            "Manual POO", Category.Textbook, Condition.Good, 50m, description);

        // Act
        var response = await Client.PostAsJsonAsync("/api/v1/listings", request, Json);

        // Assert: ValidationFilter catches the too-long description at the edge; errors.description names the field.
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        document.RootElement.GetProperty("status").GetInt32().Should().Be(400);
        document.RootElement.GetProperty("code").GetString().Should().Be("Request.Invalid");
        document.RootElement.GetProperty("errors").TryGetProperty("description", out _).Should().BeTrue();

        var count = await QueryDbAsync(db => db.Set<Listing>().CountAsync());
        count.Should().Be(0);
    }

    [Fact]
    public async Task Given_NoToken_When_CreatingListing_Then_Returns401AndSavesNothing()
    {
        // Arrange
        var request = new CreateListingRequest("Manual POO", Category.Textbook, Condition.Good, 50m);

        // Act
        var response = await Client.PostAsJsonAsync("/api/v1/listings", request, Json);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");

        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem!.Status.Should().Be((int)HttpStatusCode.Unauthorized);
        problem.Code.Should().Be("Auth.Unauthorized");
        problem.Instance.Should().Be("/api/v1/listings");
        problem.TraceId.Should().NotBeEmpty();

        var count = await QueryDbAsync(db => db.Set<Listing>().CountAsync());
        count.Should().Be(0);
    }

    [Fact]
    public async Task Given_RepositoryReportsDuplicateId_When_CreatingListing_Then_Returns409AndSavesNothing()
    {
        // Arrange
        await using var app = Factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IListingRepository>();
                services.AddScoped<IListingRepository, DuplicateIdListingRepository>();
            }));
        var client = app.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", TestTokens.Create(SellerId));
        var request = new CreateListingRequest("Manual POO", Category.Textbook, Condition.Good, 50m);

        // Act
        var response = await client.PostAsJsonAsync("/api/v1/listings", request, Json);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Conflict);

        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem!.Code.Should().Be("Listing.Duplicate");
        var count = await QueryDbAsync(db => db.Set<Listing>().CountAsync());
        count.Should().Be(0);
    }

    [Fact]
    public async Task Given_NoCategory_When_CreatingListing_Then_Returns201AndSavesDraftWithoutCategory()
    {
        // Arrange: a draft needs only a title; the category is required when publishing.
        AuthenticateAs(SellerId);
        var body = new { title = "Manual POO", condition = Condition.Good, price = 50m };

        // Act
        var response = await Client.PostAsJsonAsync("/api/v1/listings", body, Json);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);

        var saved = await QueryDbAsync(db => db.Set<Listing>().AsNoTracking().SingleAsync());
        saved.Status.Should().Be(ListingStatus.Draft);
        saved.Category.Should().BeNull();
    }

    [Fact]
    public async Task Given_NoCondition_When_CreatingListing_Then_Returns201AndSavesDraftWithoutCondition()
    {
        // Arrange: a draft needs only a title; the condition is required when publishing.
        AuthenticateAs(SellerId);
        var body = new { title = "Manual POO", category = Category.Textbook, price = 50m };

        // Act
        var response = await Client.PostAsJsonAsync("/api/v1/listings", body, Json);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);

        var saved = await QueryDbAsync(db => db.Set<Listing>().AsNoTracking().SingleAsync());
        saved.Status.Should().Be(ListingStatus.Draft);
        saved.Condition.Should().BeNull();
    }

    [Fact]
    public async Task Given_SuggestionDifferentFromChosenCategory_When_CreatingListing_Then_Returns201AndRecordsCategoryExample()
    {
        // Arrange
        AuthenticateAs(SellerId);
        var request = new CreateListingRequest(
            "Manual POO", Category.Textbook, Condition.Good, 50m, "Putin folosit.", SuggestedCategory: "Notes");

        // Act
        var response = await Client.PostAsJsonAsync("/api/v1/listings", request, Json);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);

        var body = await response.Content.ReadFromJsonAsync<CreateListingResponse>(Json);
        body!.Category.Should().Be(Category.Textbook);

        var example = await QueryDbAsync(db => db.Set<TrainingExample>().AsNoTracking().SingleAsync());
        example.ListingId.Should().Be(body.Id);
        example.Kind.Should().Be(TrainingExampleKind.Category);
        example.Label.Should().Be("Textbook");
        example.Source.Should().Be(TrainingExampleSource.SellerChoice);
        example.Title.Should().Be("Manual POO");
        example.Description.Should().Be("Putin folosit.");
        example.CreatedBy.Should().Be(SellerId);
        example.UpdatedAt.Should().BeNull();

        var saved = await QueryDbAsync(db => db.Set<Listing>().AsNoTracking().SingleAsync());
        saved.Id.Should().Be(body.Id);
        saved.Category.Should().Be(Category.Textbook);
    }

    [Fact]
    public async Task Given_ActivePickupPoint_When_CreatingListing_Then_Returns201AndSavesWithThatPoint()
    {
        // Arrange
        var point = PickupPoint.Create("Biblioteca", PickupPointKind.Library, 45.75, 21.23, CreatedAt).Value;
        await SeedAsync(point);
        AuthenticateAs(SellerId);
        var request = new CreateListingRequest(
            "Manual POO", Category.Textbook, Condition.Good, 50m, PickupPointId: point.Id);

        // Act
        var response = await Client.PostAsJsonAsync("/api/v1/listings", request, Json);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);

        var saved = await QueryDbAsync(db => db.Set<Listing>().AsNoTracking().SingleAsync());
        saved.PickupPointId.Should().Be(point.Id);
    }

    [Fact]
    public async Task Given_UnknownPickupPoint_When_CreatingListing_Then_Returns404AndSavesNothing()
    {
        // Arrange
        AuthenticateAs(SellerId);
        var unknownId = Guid.NewGuid();
        var request = new CreateListingRequest(
            "Manual POO", Category.Textbook, Condition.Good, 50m, PickupPointId: unknownId);

        // Act
        var response = await Client.PostAsJsonAsync("/api/v1/listings", request, Json);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);

        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem!.Code.Should().Be("PickupPoint.NotFound");
        var count = await QueryDbAsync(db => db.Set<Listing>().CountAsync());
        count.Should().Be(0);
    }

    [Fact]
    public async Task Given_InactivePickupPoint_When_CreatingListing_Then_Returns400AndSavesNothing()
    {
        // Arrange
        var point = PickupPoint.Create(
            "Biblioteca", PickupPointKind.Library, 45.75, 21.23, CreatedAt, isActive: false).Value;
        await SeedAsync(point);
        AuthenticateAs(SellerId);
        var request = new CreateListingRequest(
            "Manual POO", Category.Textbook, Condition.Good, 50m, PickupPointId: point.Id);

        // Act
        var response = await Client.PostAsJsonAsync("/api/v1/listings", request, Json);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem!.Code.Should().Be("PickupPoint.Inactive");
        var count = await QueryDbAsync(db => db.Set<Listing>().CountAsync());
        count.Should().Be(0);
    }

    [Fact]
    public async Task Given_CustomPickup_When_CreatingListing_Then_Returns201AndSavesWithCustomPickup()
    {
        // Arrange
        AuthenticateAs(SellerId);
        var request = new CreateListingRequest(
            "Manual POO", Category.Textbook, Condition.Good, 50m,
            CustomPickup: new CustomPickupDto(47.1585, 27.6014, "  Kaufland Marasti  "));

        // Act
        var response = await Client.PostAsJsonAsync("/api/v1/listings", request, Json);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);

        var body = await response.Content.ReadFromJsonAsync<CreateListingResponse>(Json);
        body!.CustomPickup.Should().NotBeNull();
        body.CustomPickup!.Label.Should().Be("Kaufland Marasti");
        body.CustomPickup.Latitude.Should().Be(47.1585);
        body.CustomPickup.Longitude.Should().Be(27.6014);
        body.PickupPointId.Should().BeNull();

        var saved = await QueryDbAsync(db => db.Set<Listing>().AsNoTracking().SingleAsync());
        saved.CustomPickup.Should().NotBeNull();
        saved.CustomPickup!.Label.Should().Be("Kaufland Marasti");
        saved.PickupPointId.Should().BeNull();
    }

    [Fact]
    public async Task Given_BothPickupPointAndCustomPickup_When_CreatingListing_Then_Returns400AndSavesNothing()
    {
        // Arrange
        var point = PickupPoint.Create("Biblioteca", PickupPointKind.Library, 45.75, 21.23, CreatedAt).Value;
        await SeedAsync(point);
        AuthenticateAs(SellerId);
        var request = new CreateListingRequest(
            "Manual POO", Category.Textbook, Condition.Good, 50m,
            PickupPointId: point.Id,
            CustomPickup: new CustomPickupDto(47.1585, 27.6014, "Kaufland Marasti"));

        // Act
        var response = await Client.PostAsJsonAsync("/api/v1/listings", request, Json);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem!.Code.Should().Be("Listing.PickupAmbiguous");

        var count = await QueryDbAsync(db => db.Set<Listing>().CountAsync());
        count.Should().Be(0);
    }

    [Fact]
    public async Task Given_InvalidCustomPickupLabel_When_CreatingListing_Then_Returns400AndSavesNothing()
    {
        // Arrange
        AuthenticateAs(SellerId);
        var request = new CreateListingRequest(
            "Manual POO", Category.Textbook, Condition.Good, 50m,
            CustomPickup: new CustomPickupDto(47.1585, 27.6014, "   "));

        // Act
        var response = await Client.PostAsJsonAsync("/api/v1/listings", request, Json);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem!.Code.Should().Be("CustomPickup.LabelEmpty");

        var count = await QueryDbAsync(db => db.Set<Listing>().CountAsync());
        count.Should().Be(0);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("Books")]
    [InlineData("textbook")]
    public async Task Given_MissingInvalidOrSameSuggestion_When_CreatingListing_Then_Returns201AndRecordsNoExample(string? suggested)
    {
        // Arrange
        AuthenticateAs(SellerId);
        var request = new CreateListingRequest(
            "Manual POO", Category.Textbook, Condition.Good, 50m, SuggestedCategory: suggested);

        // Act
        var response = await Client.PostAsJsonAsync("/api/v1/listings", request, Json);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);

        var body = await response.Content.ReadFromJsonAsync<CreateListingResponse>(Json);
        body!.Title.Should().Be("Manual POO");
        body.SellerId.Should().Be(SellerId);
        body.Category.Should().Be(Category.Textbook);
        body.Status.Should().Be(ListingStatus.Draft);
        body.Version.Should().Be(1);
        response.Headers.Location!.ToString().Should().EndWith($"/api/v1/listings/{body.Id}");

        var saved = await QueryDbAsync(db => db.Set<Listing>().AsNoTracking().SingleAsync());
        saved.Id.Should().Be(body.Id);
        saved.Category.Should().Be(Category.Textbook);
        var examples = await QueryDbAsync(db => db.Set<TrainingExample>().CountAsync());
        examples.Should().Be(0);
    }
}
