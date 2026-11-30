using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.PickupPoints;
using CampusMarket.Api.Features.PickupPoints.UpdatePickupPoint;
using CampusMarket.UnitTests.Fakes;

namespace CampusMarket.UnitTests.Features.PickupPoints.UpdatePickupPoint;

public class UpdatePickupPointHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid AdminId = new("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");

    [Fact]
    public async Task Given_ExistingPoint_When_HandlingValidCommand_Then_UpdatesAndSavesOnce()
    {
        var repository = new FakePickupPointRepository();
        var id = repository.Seed("Old", PickupPointKind.Dorm, 45.0, 21.0, isActive: true);
        var unitOfWork = new FakeUnitOfWork();
        var handler = new UpdatePickupPointHandler(repository, new FakeAuditLogRepository(), unitOfWork, new FixedTimeProvider(Now));
        var command = new UpdatePickupPointCommand(
            id, "  New  ", PickupPointKind.Faculty, 46.0, 22.0, false, AdminId);

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(id);
        repository.Items[id].Name.Should().Be("New");
        repository.Items[id].Kind.Should().Be(PickupPointKind.Faculty);
        repository.Items[id].Latitude.Should().Be(46.0);
        repository.Items[id].Longitude.Should().Be(22.0);
        repository.Items[id].IsActive.Should().BeFalse();
        repository.UpdateCount.Should().Be(1);
        unitOfWork.SaveCount.Should().Be(1);
    }

    [Fact]
    public async Task Given_NullKind_When_Handling_Then_ReturnsKindRequiredAndChangesNothing()
    {
        var repository = new FakePickupPointRepository();
        var id = repository.Seed("Keep", PickupPointKind.Library, 45.0, 21.0);
        var unitOfWork = new FakeUnitOfWork();
        var handler = new UpdatePickupPointHandler(repository, new FakeAuditLogRepository(), unitOfWork, new FixedTimeProvider(Now));
        var command = new UpdatePickupPointCommand(id, "New", null, 46.0, 22.0, true, AdminId);

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("PickupPoint.KindRequired");
        result.Error.Message.Should().Be("Kind is required.");
        repository.Items[id].Name.Should().Be("Keep");
        repository.UpdateCount.Should().Be(0);
        unitOfWork.SaveCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_NullIsActive_When_Handling_Then_ReturnsIsActiveRequiredAndChangesNothing()
    {
        var repository = new FakePickupPointRepository();
        var id = repository.Seed("Keep", PickupPointKind.Library, 45.0, 21.0);
        var unitOfWork = new FakeUnitOfWork();
        var handler = new UpdatePickupPointHandler(repository, new FakeAuditLogRepository(), unitOfWork, new FixedTimeProvider(Now));
        var command = new UpdatePickupPointCommand(id, "New", PickupPointKind.Library, 46.0, 22.0, null, AdminId);

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("PickupPoint.IsActiveRequired");
        result.Error.Message.Should().Be("isActive is required.");
        repository.Items[id].Name.Should().Be("Keep");
        repository.UpdateCount.Should().Be(0);
        unitOfWork.SaveCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_UnknownId_When_Handling_Then_ReturnsNotFoundAndChangesNothing()
    {
        var repository = new FakePickupPointRepository();
        var unitOfWork = new FakeUnitOfWork();
        var handler = new UpdatePickupPointHandler(repository, new FakeAuditLogRepository(), unitOfWork, new FixedTimeProvider(Now));
        var unknownId = new Guid("22222222-2222-2222-2222-222222222222");
        var command = new UpdatePickupPointCommand(
            unknownId, "Library", PickupPointKind.Library, 45.0, 21.0, true, AdminId);

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.NotFound);
        result.Error.Code.Should().Be("PickupPoint.NotFound");
        result.Error.Message.Should().Be($"Pickup point '{unknownId}' was not found.");
        repository.UpdateCount.Should().Be(0);
        unitOfWork.SaveCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_InvalidCoordinates_When_Handling_Then_ReturnsDomainErrorAndChangesNothing()
    {
        var repository = new FakePickupPointRepository();
        var id = repository.Seed("Keep", PickupPointKind.Library, 45.0, 21.0);
        var unitOfWork = new FakeUnitOfWork();
        var handler = new UpdatePickupPointHandler(repository, new FakeAuditLogRepository(), unitOfWork, new FixedTimeProvider(Now));
        var command = new UpdatePickupPointCommand(id, "New", PickupPointKind.Library, 200.0, 21.0, true, AdminId);

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("PickupPoint.LatitudeInvalid");
        result.Error.Message.Should().Be("Latitude must be between -90 and 90.");
        repository.Items[id].Name.Should().Be("Keep");
        repository.Items[id].Latitude.Should().Be(45.0);
        repository.UpdateCount.Should().Be(0);
        unitOfWork.SaveCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_NullKindOnUnknownId_When_Handling_Then_ReturnsKindRequiredFirst()
    {
        var repository = new FakePickupPointRepository();
        var unitOfWork = new FakeUnitOfWork();
        var handler = new UpdatePickupPointHandler(repository, new FakeAuditLogRepository(), unitOfWork, new FixedTimeProvider(Now));
        var command = new UpdatePickupPointCommand(
            Guid.NewGuid(), "Library", null, 45.0, 21.0, true, AdminId);

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("PickupPoint.KindRequired");
        result.Error.Message.Should().Be("Kind is required.");
    }

    [Fact]
    public async Task Given_NullIsActiveOnUnknownId_When_Handling_Then_ReturnsIsActiveRequiredFirst()
    {
        var repository = new FakePickupPointRepository();
        var unitOfWork = new FakeUnitOfWork();
        var handler = new UpdatePickupPointHandler(repository, new FakeAuditLogRepository(), unitOfWork, new FixedTimeProvider(Now));
        var command = new UpdatePickupPointCommand(
            Guid.NewGuid(), "Library", PickupPointKind.Library, 45.0, 21.0, null, AdminId);

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("PickupPoint.IsActiveRequired");
        result.Error.Message.Should().Be("isActive is required.");
    }
}
