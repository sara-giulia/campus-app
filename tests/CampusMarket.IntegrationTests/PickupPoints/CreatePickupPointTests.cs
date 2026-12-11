using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.PickupPoints;
using CampusMarket.Api.Features.PickupPoints.CreatePickupPoint;
using CampusMarket.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace CampusMarket.IntegrationTests.PickupPoints;

public sealed class CreatePickupPointTests : IntegrationTestBase
{
    private static readonly Guid AdminId = Guid.Parse("33333333-3333-3333-3333-333333333333");
    private static readonly Guid StudentId = Guid.Parse("22222222-2222-2222-2222-222222222222");

    [Fact]
    public async Task Given_ValidRequest_When_Creating_Then_Returns201AndSavesPoint()
    {
        // Arrange
        AuthenticateAs(AdminId, "Admin");
        var request = new CreatePickupPointRequest("  Biblioteca Centrală  ", PickupPointKind.Library, 45.75, 21.23);

        // Act
        var response = await Client.PostAsJsonAsync("/api/v1/pickup-points", request, Json);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);

        var body = await response.Content.ReadFromJsonAsync<CreatePickupPointResponse>(Json);
        body!.Name.Should().Be("Biblioteca Centrală");
        body.Kind.Should().Be(PickupPointKind.Library);
        body.Latitude.Should().Be(45.75);
        body.Longitude.Should().Be(21.23);
        body.IsActive.Should().BeTrue();
        response.Headers.Location!.ToString().Should().EndWith($"/api/v1/pickup-points/{body.Id}");

        var saved = await QueryDbAsync(db => db.Set<PickupPoint>().AsNoTracking().SingleAsync());
        saved.Id.Should().Be(body.Id);
        saved.Name.Should().Be("Biblioteca Centrală");
        saved.Kind.Should().Be(PickupPointKind.Library);
        saved.IsActive.Should().BeTrue();
    }

    [Fact]
    public async Task Given_IsActiveFalse_When_Creating_Then_SavesInactivePoint()
    {
        // Arrange
        AuthenticateAs(AdminId, "Admin");
        var request = new CreatePickupPointRequest("Biblioteca", PickupPointKind.Library, 45.75, 21.23, IsActive: false);

        // Act
        var response = await Client.PostAsJsonAsync("/api/v1/pickup-points", request, Json);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);

        var saved = await QueryDbAsync(db => db.Set<PickupPoint>().AsNoTracking().SingleAsync());
        saved.IsActive.Should().BeFalse();
    }

    [Fact]
    public async Task Given_NoKind_When_Creating_Then_Returns400KindRequiredAndSavesNothing()
    {
        // Arrange
        AuthenticateAs(AdminId, "Admin");
        var body = new { name = "Biblioteca", latitude = 45.75, longitude = 21.23, isActive = true };

        // Act
        var response = await Client.PostAsJsonAsync("/api/v1/pickup-points", body, Json);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem!.Code.Should().Be("PickupPoint.KindRequired");
        problem.Detail.Should().Be("Kind is required.");

        var count = await QueryDbAsync(db => db.Set<PickupPoint>().CountAsync());
        count.Should().Be(0);
    }

    [Fact]
    public async Task Given_EmptyName_When_Creating_Then_Returns400AndSavesNothing()
    {
        // Arrange
        AuthenticateAs(AdminId, "Admin");
        var request = new CreatePickupPointRequest("   ", PickupPointKind.Library, 45.75, 21.23);

        // Act
        var response = await Client.PostAsJsonAsync("/api/v1/pickup-points", request, Json);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem!.Code.Should().Be("PickupPoint.NameEmpty");
        var count = await QueryDbAsync(db => db.Set<PickupPoint>().CountAsync());
        count.Should().Be(0);
    }

    [Fact]
    public async Task Given_InvalidLatitude_When_Creating_Then_Returns400AndSavesNothing()
    {
        // Arrange
        AuthenticateAs(AdminId, "Admin");
        var request = new CreatePickupPointRequest("Biblioteca", PickupPointKind.Library, 91.0, 21.23);

        // Act
        var response = await Client.PostAsJsonAsync("/api/v1/pickup-points", request, Json);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem!.Code.Should().Be("PickupPoint.LatitudeInvalid");
        var count = await QueryDbAsync(db => db.Set<PickupPoint>().CountAsync());
        count.Should().Be(0);
    }

    [Fact]
    public async Task Given_InvalidLongitude_When_Creating_Then_Returns400AndSavesNothing()
    {
        // Arrange
        AuthenticateAs(AdminId, "Admin");
        var request = new CreatePickupPointRequest("Biblioteca", PickupPointKind.Library, 45.75, -181.0);

        // Act
        var response = await Client.PostAsJsonAsync("/api/v1/pickup-points", request, Json);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem!.Code.Should().Be("PickupPoint.LongitudeInvalid");
        var count = await QueryDbAsync(db => db.Set<PickupPoint>().CountAsync());
        count.Should().Be(0);
    }

    [Fact]
    public async Task Given_NameTooLong_When_Creating_Then_Returns400AndSavesNothing()
    {
        // Arrange
        AuthenticateAs(AdminId, "Admin");
        var name = new string('a', 101);
        var request = new CreatePickupPointRequest(name, PickupPointKind.Library, 45.75, 21.23);

        // Act
        var response = await Client.PostAsJsonAsync("/api/v1/pickup-points", request, Json);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem!.Code.Should().Be("PickupPoint.NameTooLong");
        var count = await QueryDbAsync(db => db.Set<PickupPoint>().CountAsync());
        count.Should().Be(0);
    }

    [Fact]
    public async Task Given_NoToken_When_Creating_Then_Returns401AndSavesNothing()
    {
        // Arrange
        var request = new CreatePickupPointRequest("Biblioteca", PickupPointKind.Library, 45.75, 21.23);

        // Act
        var response = await Client.PostAsJsonAsync("/api/v1/pickup-points", request, Json);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var count = await QueryDbAsync(db => db.Set<PickupPoint>().CountAsync());
        count.Should().Be(0);
    }

    [Fact]
    public async Task Given_RepositoryReportsDuplicateId_When_Creating_Then_Returns409AndSavesNothing()
    {
        // Arrange
        await using var app = Factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IPickupPointRepository>();
                services.AddScoped<IPickupPointRepository, DuplicateIdPickupPointRepository>();
            }));
        var client = app.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", TestTokens.Create(AdminId, "Admin"));
        var request = new CreatePickupPointRequest("Biblioteca", PickupPointKind.Library, 45.75, 21.23);

        // Act
        var response = await client.PostAsJsonAsync("/api/v1/pickup-points", request, Json);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Conflict);

        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem!.Code.Should().Be("PickupPoint.Duplicate");
        var count = await QueryDbAsync(db => db.Set<PickupPoint>().CountAsync());
        count.Should().Be(0);
    }

    [Fact]
    public async Task Given_Student_When_Creating_Then_Returns403AndSavesNothing()
    {
        // Arrange
        AuthenticateAs(StudentId);
        var request = new CreatePickupPointRequest("Biblioteca", PickupPointKind.Library, 45.75, 21.23);

        // Act
        var response = await Client.PostAsJsonAsync("/api/v1/pickup-points", request, Json);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var count = await QueryDbAsync(db => db.Set<PickupPoint>().CountAsync());
        count.Should().Be(0);
    }
}
