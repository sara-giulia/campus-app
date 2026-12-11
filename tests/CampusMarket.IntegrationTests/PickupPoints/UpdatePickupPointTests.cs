using System.Net;
using System.Net.Http.Json;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.PickupPoints;
using CampusMarket.Api.Features.PickupPoints.UpdatePickupPoint;
using CampusMarket.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace CampusMarket.IntegrationTests.PickupPoints;

public sealed class UpdatePickupPointTests : IntegrationTestBase
{
    private static readonly Guid AdminId = Guid.Parse("33333333-3333-3333-3333-333333333333");
    private static readonly Guid StudentId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly DateTimeOffset CreatedAt = new(2026, 10, 1, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Given_ValidRequest_When_Updating_Then_Returns204AndSavesChanges()
    {
        // Arrange
        var point = PickupPoint.Create("Old Name", PickupPointKind.Library, 45.75, 21.23, CreatedAt).Value;
        await SeedAsync(point);
        AuthenticateAs(AdminId, "Admin");
        var request = new UpdatePickupPointRequest("  New Name  ", PickupPointKind.Dorm, 45.80, 21.25, IsActive: false);

        // Act
        var response = await Client.PutAsJsonAsync($"/api/v1/pickup-points/{point.Id}", request, Json);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await response.Content.ReadAsStringAsync()).Should().BeEmpty();

        var saved = await QueryDbAsync(db => db.Set<PickupPoint>().AsNoTracking().SingleAsync());
        saved.Name.Should().Be("New Name");
        saved.Kind.Should().Be(PickupPointKind.Dorm);
        saved.Latitude.Should().Be(45.80);
        saved.Longitude.Should().Be(21.25);
        saved.IsActive.Should().BeFalse();
    }

    [Fact]
    public async Task Given_NoKind_When_Updating_Then_Returns400KindRequiredAndKeepsPoint()
    {
        // Arrange
        var point = PickupPoint.Create("Library", PickupPointKind.Library, 45.75, 21.23, CreatedAt).Value;
        await SeedAsync(point);
        AuthenticateAs(AdminId, "Admin");
        var body = new { name = "Library", latitude = 45.75, longitude = 21.23, isActive = true };

        // Act
        var response = await Client.PutAsJsonAsync($"/api/v1/pickup-points/{point.Id}", body, Json);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem!.Code.Should().Be("PickupPoint.KindRequired");
        var saved = await QueryDbAsync(db => db.Set<PickupPoint>().AsNoTracking().SingleAsync());
        saved.Name.Should().Be("Library");
    }

    [Fact]
    public async Task Given_NoIsActive_When_Updating_Then_Returns400IsActiveRequiredAndKeepsPoint()
    {
        // Arrange
        var point = PickupPoint.Create("Library", PickupPointKind.Library, 45.75, 21.23, CreatedAt).Value;
        await SeedAsync(point);
        AuthenticateAs(AdminId, "Admin");
        var body = new { name = "Library", kind = PickupPointKind.Library, latitude = 45.75, longitude = 21.23 };

        // Act
        var response = await Client.PutAsJsonAsync($"/api/v1/pickup-points/{point.Id}", body, Json);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem!.Code.Should().Be("PickupPoint.IsActiveRequired");
        problem.Detail.Should().Be("isActive is required.");

        var saved = await QueryDbAsync(db => db.Set<PickupPoint>().AsNoTracking().SingleAsync());
        saved.Name.Should().Be("Library");
    }

    [Fact]
    public async Task Given_UnknownId_When_Updating_Then_Returns404()
    {
        // Arrange
        AuthenticateAs(AdminId, "Admin");
        var unknownId = Guid.NewGuid();
        var request = new UpdatePickupPointRequest("Name", PickupPointKind.Library, 45.75, 21.23, IsActive: true);

        // Act
        var response = await Client.PutAsJsonAsync($"/api/v1/pickup-points/{unknownId}", request, Json);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);

        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem!.Code.Should().Be("PickupPoint.NotFound");
    }

    [Fact]
    public async Task Given_InvalidCoordinates_When_Updating_Then_Returns400AndKeepsPoint()
    {
        // Arrange
        var point = PickupPoint.Create("Library", PickupPointKind.Library, 45.75, 21.23, CreatedAt).Value;
        await SeedAsync(point);
        AuthenticateAs(AdminId, "Admin");
        var request = new UpdatePickupPointRequest("Library", PickupPointKind.Library, 95.0, 21.23, IsActive: true);

        // Act
        var response = await Client.PutAsJsonAsync($"/api/v1/pickup-points/{point.Id}", request, Json);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem!.Code.Should().Be("PickupPoint.LatitudeInvalid");
        var saved = await QueryDbAsync(db => db.Set<PickupPoint>().AsNoTracking().SingleAsync());
        saved.Latitude.Should().Be(45.75);
    }

    [Fact]
    public async Task Given_NoToken_When_Updating_Then_Returns401AndKeepsPoint()
    {
        // Arrange
        var point = PickupPoint.Create("Library", PickupPointKind.Library, 45.75, 21.23, CreatedAt).Value;
        await SeedAsync(point);
        var request = new UpdatePickupPointRequest("New", PickupPointKind.Dorm, 45.80, 21.25, IsActive: false);

        // Act
        var response = await Client.PutAsJsonAsync($"/api/v1/pickup-points/{point.Id}", request, Json);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var saved = await QueryDbAsync(db => db.Set<PickupPoint>().AsNoTracking().SingleAsync());
        saved.Name.Should().Be("Library");
    }

    [Fact]
    public async Task Given_Student_When_Updating_Then_Returns403AndKeepsPoint()
    {
        // Arrange
        var point = PickupPoint.Create("Library", PickupPointKind.Library, 45.75, 21.23, CreatedAt).Value;
        await SeedAsync(point);
        AuthenticateAs(StudentId);
        var request = new UpdatePickupPointRequest("New", PickupPointKind.Dorm, 45.80, 21.25, IsActive: false);

        // Act
        var response = await Client.PutAsJsonAsync($"/api/v1/pickup-points/{point.Id}", request, Json);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var saved = await QueryDbAsync(db => db.Set<PickupPoint>().AsNoTracking().SingleAsync());
        saved.Name.Should().Be("Library");
    }
}
