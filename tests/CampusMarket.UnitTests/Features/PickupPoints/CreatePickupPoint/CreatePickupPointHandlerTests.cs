using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.PickupPoints;
using CampusMarket.Api.Features.PickupPoints.CreatePickupPoint;
using CampusMarket.UnitTests.Fakes;

namespace CampusMarket.UnitTests.Features.PickupPoints.CreatePickupPoint;

public class CreatePickupPointHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid AdminId = new("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");

    [Fact]
    public async Task Given_ValidCommand_When_Handling_Then_StoresAndSavesOnce()
    {
        var repository = new FakePickupPointRepository();
        var unitOfWork = new FakeUnitOfWork();
        var handler = new CreatePickupPointHandler(repository, new FakeAuditLogRepository(), unitOfWork, new FixedTimeProvider(Now));
        var command = new CreatePickupPointCommand(
            "  Biblioteca Centrală  ", PickupPointKind.Library, 45.75, 21.23, true, AdminId);

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Name.Should().Be("Biblioteca Centrală");
        result.Value.Kind.Should().Be(PickupPointKind.Library);
        result.Value.Latitude.Should().Be(45.75);
        result.Value.Longitude.Should().Be(21.23);
        result.Value.IsActive.Should().BeTrue();
        repository.Items.Should().ContainKey(result.Value.Id);
        repository.Items[result.Value.Id].Name.Should().Be("Biblioteca Centrală");
        unitOfWork.SaveCount.Should().Be(1);
    }

    [Fact]
    public async Task Given_InactiveFlag_When_Handling_Then_StoresInactivePoint()
    {
        var repository = new FakePickupPointRepository();
        var unitOfWork = new FakeUnitOfWork();
        var handler = new CreatePickupPointHandler(repository, new FakeAuditLogRepository(), unitOfWork, new FixedTimeProvider(Now));
        var command = new CreatePickupPointCommand(
            "Old Dorm", PickupPointKind.Dorm, 45.0, 21.0, false, AdminId);

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.IsActive.Should().BeFalse();
        repository.Items[result.Value.Id].IsActive.Should().BeFalse();
    }

    [Fact]
    public async Task Given_NullKind_When_Handling_Then_ReturnsKindRequiredAndDoesNotSave()
    {
        var repository = new FakePickupPointRepository();
        var unitOfWork = new FakeUnitOfWork();
        var handler = new CreatePickupPointHandler(repository, new FakeAuditLogRepository(), unitOfWork, new FixedTimeProvider(Now));
        var command = new CreatePickupPointCommand("Library", null, 45.0, 21.0, true, AdminId);

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("PickupPoint.KindRequired");
        result.Error.Message.Should().Be("Kind is required.");
        repository.Items.Should().BeEmpty();
        unitOfWork.SaveCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_BlankName_When_Handling_Then_ReturnsNameEmptyAndDoesNotSave()
    {
        var repository = new FakePickupPointRepository();
        var unitOfWork = new FakeUnitOfWork();
        var handler = new CreatePickupPointHandler(repository, new FakeAuditLogRepository(), unitOfWork, new FixedTimeProvider(Now));
        var command = new CreatePickupPointCommand("  ", PickupPointKind.Library, 45.0, 21.0, true, AdminId);

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("PickupPoint.NameEmpty");
        result.Error.Message.Should().Be("Name must not be empty.");
        repository.Items.Should().BeEmpty();
        unitOfWork.SaveCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_NameTooLong_When_Handling_Then_ReturnsNameTooLongAndDoesNotSave()
    {
        var repository = new FakePickupPointRepository();
        var unitOfWork = new FakeUnitOfWork();
        var handler = new CreatePickupPointHandler(repository, new FakeAuditLogRepository(), unitOfWork, new FixedTimeProvider(Now));
        var name = new string('a', PickupPoint.MaxNameLength + 1);
        var command = new CreatePickupPointCommand(name, PickupPointKind.Library, 45.0, 21.0, true, AdminId);

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("PickupPoint.NameTooLong");
        result.Error.Message.Should().Be($"Name must have at most {PickupPoint.MaxNameLength} characters.");
        repository.Items.Should().BeEmpty();
        unitOfWork.SaveCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_InvalidLatitude_When_Handling_Then_ReturnsLatitudeInvalidAndDoesNotSave()
    {
        var repository = new FakePickupPointRepository();
        var unitOfWork = new FakeUnitOfWork();
        var handler = new CreatePickupPointHandler(repository, new FakeAuditLogRepository(), unitOfWork, new FixedTimeProvider(Now));
        var command = new CreatePickupPointCommand("Library", PickupPointKind.Library, 91.0, 21.0, true, AdminId);

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("PickupPoint.LatitudeInvalid");
        result.Error.Message.Should().Be("Latitude must be between -90 and 90.");
        repository.Items.Should().BeEmpty();
        unitOfWork.SaveCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_InvalidLongitude_When_Handling_Then_ReturnsLongitudeInvalidAndDoesNotSave()
    {
        var repository = new FakePickupPointRepository();
        var unitOfWork = new FakeUnitOfWork();
        var handler = new CreatePickupPointHandler(repository, new FakeAuditLogRepository(), unitOfWork, new FixedTimeProvider(Now));
        var command = new CreatePickupPointCommand("Library", PickupPointKind.Library, 45.0, -181.0, true, AdminId);

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("PickupPoint.LongitudeInvalid");
        result.Error.Message.Should().Be("Longitude must be between -180 and 180.");
        repository.Items.Should().BeEmpty();
        unitOfWork.SaveCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_RepositoryRejectsId_When_Handling_Then_ReturnsConflictAndDoesNotSave()
    {
        var repository = new FakePickupPointRepository { RejectAdd = true };
        var unitOfWork = new FakeUnitOfWork();
        var handler = new CreatePickupPointHandler(repository, new FakeAuditLogRepository(), unitOfWork, new FixedTimeProvider(Now));
        var command = new CreatePickupPointCommand(
            "Library", PickupPointKind.Library, 45.0, 21.0, true, AdminId);

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Conflict);
        result.Error.Code.Should().Be("PickupPoint.Duplicate");
        result.Error.Message.Should().StartWith("A pickup point with id '");
        result.Error.Message.Should().EndWith("' already exists.");
        repository.Items.Should().BeEmpty();
        unitOfWork.SaveCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_NullKindAndBlankName_When_Handling_Then_ReturnsKindRequiredFirst()
    {
        var repository = new FakePickupPointRepository();
        var unitOfWork = new FakeUnitOfWork();
        var handler = new CreatePickupPointHandler(repository, new FakeAuditLogRepository(), unitOfWork, new FixedTimeProvider(Now));
        var command = new CreatePickupPointCommand("  ", null, 45.0, 21.0, true, AdminId);

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("PickupPoint.KindRequired");
        result.Error.Message.Should().Be("Kind is required.");
    }
}
