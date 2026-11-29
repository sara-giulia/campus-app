using CampusMarket.Api.Domain.PickupPoints;
using CampusMarket.Api.Features.PickupPoints.GetPickupPoints;
using CampusMarket.UnitTests.Fakes;

namespace CampusMarket.UnitTests.Features.PickupPoints.GetPickupPoints;

public class GetPickupPointsHandlerTests
{
    private static readonly string[] ExpectedNamesOrdered =
        ["Automatică", "Căminul 1", "Library"];

    [Fact]
    public async Task Given_ActiveAndInactivePoints_When_HandlingWithoutInclude_Then_ReturnsActiveOnly()
    {
        var repository = new FakePickupPointRepository();
        repository.Seed("Library", PickupPointKind.Library, isActive: true);
        repository.Seed("Old Dorm", PickupPointKind.Dorm, isActive: false);
        var handler = new GetPickupPointsHandler(repository);

        var result = await handler.HandleAsync(new GetPickupPointsQuery(IncludeInactive: false), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Should().HaveCount(1);
        result.Value.Items[0].Name.Should().Be("Library");
        result.Value.Items[0].IsActive.Should().BeTrue();
        result.Value.Count.Should().Be(1);
        repository.UpdateCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_ActiveAndInactivePoints_When_HandlingWithInclude_Then_ReturnsAllOrderedByName()
    {
        var repository = new FakePickupPointRepository();
        repository.Seed("Library", PickupPointKind.Library, isActive: true);
        repository.Seed("Căminul 1", PickupPointKind.Dorm, isActive: false);
        repository.Seed("Automatică", PickupPointKind.Faculty, isActive: true);
        var handler = new GetPickupPointsHandler(repository);

        var result = await handler.HandleAsync(new GetPickupPointsQuery(IncludeInactive: true), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Should().HaveCount(3);
        result.Value.Items.Select(i => i.Name).Should().ContainInOrder(ExpectedNamesOrdered);
        result.Value.Count.Should().Be(3);
        repository.UpdateCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_NoPoints_When_Handling_Then_ReturnsEmpty()
    {
        var repository = new FakePickupPointRepository();
        var handler = new GetPickupPointsHandler(repository);

        var result = await handler.HandleAsync(new GetPickupPointsQuery(IncludeInactive: false), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Should().BeEmpty();
        result.Value.Count.Should().Be(0);
        repository.UpdateCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_ActivePoint_When_HandlingWithInclude_Then_IncludesItemFields()
    {
        var repository = new FakePickupPointRepository();
        var id = repository.Seed("Library", PickupPointKind.Library, latitude: 45.75, longitude: 21.23, isActive: true);
        var handler = new GetPickupPointsHandler(repository);

        var result = await handler.HandleAsync(new GetPickupPointsQuery(IncludeInactive: true), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        var item = result.Value.Items.Should().ContainSingle().Subject;
        item.Id.Should().Be(id);
        item.Name.Should().Be("Library");
        item.Kind.Should().Be(PickupPointKind.Library);
        item.Latitude.Should().Be(45.75);
        item.Longitude.Should().Be(21.23);
        item.IsActive.Should().BeTrue();
    }
}
