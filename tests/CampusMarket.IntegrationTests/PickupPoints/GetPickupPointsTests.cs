using System.Net;
using System.Net.Http.Json;
using CampusMarket.Api.Domain.PickupPoints;
using CampusMarket.Api.Features.PickupPoints.GetPickupPoints;
using CampusMarket.IntegrationTests.Infrastructure;
using FluentAssertions;

namespace CampusMarket.IntegrationTests.PickupPoints;

public sealed class GetPickupPointsTests : IntegrationTestBase
{
    private static readonly DateTimeOffset CreatedAt = new(2026, 10, 1, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Given_NoPoints_When_Getting_Then_Returns200AndEmptyList()
    {
        // Act
        var response = await Client.GetAsync("/api/v1/pickup-points");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<GetPickupPointsResponse>(Json);
        body!.Count.Should().Be(0);
        body.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_ActiveAndInactive_When_GettingWithoutIncludeInactive_Then_ReturnsOnlyActive()
    {
        // Arrange
        var active = PickupPoint.Create("Biblioteca Centrală", PickupPointKind.Library, 45.75, 21.23, CreatedAt).Value;
        var inactive = PickupPoint.Create("Căminul Vechi", PickupPointKind.Dorm, 45.74, 21.22, CreatedAt, isActive: false).Value;
        await SeedAsync(active, inactive);

        // Act
        var response = await Client.GetAsync("/api/v1/pickup-points");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<GetPickupPointsResponse>(Json);
        body!.Count.Should().Be(1);
        body.Items.Should().ContainSingle(i => i.Id == active.Id);
    }

    [Fact]
    public async Task Given_PointsAndAdmin_When_IncludingInactive_Then_ReturnsAllOrderedByName()
    {
        // Arrange
        var library = PickupPoint.Create("Library", PickupPointKind.Library, 45.75, 21.23, CreatedAt).Value;
        var dorm = PickupPoint.Create("Căminul 1", PickupPointKind.Dorm, 45.74, 21.22, CreatedAt).Value;
        var faculty = PickupPoint.Create("Automatică", PickupPointKind.Faculty, 45.76, 21.24, CreatedAt, isActive: false).Value;
        await SeedAsync(library, dorm, faculty);
        AuthenticateAs(Guid.Parse("33333333-3333-3333-3333-333333333333"), "Admin");

        // Act
        var response = await Client.GetAsync("/api/v1/pickup-points?includeInactive=true");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<GetPickupPointsResponse>(Json);
        body!.Count.Should().Be(3);
        body.Items.Select(i => i.Name).Should().Equal("Automatică", "Căminul 1", "Library");
    }

    [Fact]
    public async Task Given_StudentWithIncludeInactive_When_Getting_Then_ReturnsOnlyActive()
    {
        // Arrange
        var active = PickupPoint.Create("Library", PickupPointKind.Library, 45.75, 21.23, CreatedAt).Value;
        var inactive = PickupPoint.Create("Căminul Vechi", PickupPointKind.Dorm, 45.74, 21.22, CreatedAt, isActive: false).Value;
        await SeedAsync(active, inactive);
        AuthenticateAs(Guid.Parse("22222222-2222-2222-2222-222222222222"));

        // Act
        var response = await Client.GetAsync("/api/v1/pickup-points?includeInactive=true");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<GetPickupPointsResponse>(Json);
        body!.Count.Should().Be(1);
        body.Items.Should().ContainSingle(i => i.Id == active.Id);
    }
}
