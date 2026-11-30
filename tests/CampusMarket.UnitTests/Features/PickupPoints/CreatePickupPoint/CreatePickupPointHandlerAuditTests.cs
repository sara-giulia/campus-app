using CampusMarket.Api.Domain.AuditLog;
using CampusMarket.Api.Domain.PickupPoints;
using CampusMarket.Api.Features.PickupPoints.CreatePickupPoint;
using CampusMarket.UnitTests.Fakes;

namespace CampusMarket.UnitTests.Features.PickupPoints.CreatePickupPoint;

public class CreatePickupPointHandlerAuditTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid AdminId = new("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");

    private static CreatePickupPointHandler BuildHandler(FakePickupPointRepository points, FakeAuditLogRepository auditLog) =>
        new(points, auditLog, new FakeUnitOfWork(), new FixedTimeProvider(Now));

    [Fact]
    public async Task Given_ActivePoint_When_Creating_Then_RecordsPickupPointCreatedWithItsValues()
    {
        var points = new FakePickupPointRepository();
        var auditLog = new FakeAuditLogRepository();
        var handler = BuildHandler(points, auditLog);

        var result = await handler.HandleAsync(
            new CreatePickupPointCommand("  Biblioteca Centrală  ", PickupPointKind.Library, 45.75, 21.23, true, AdminId),
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        var entry = auditLog.Items.Should().ContainSingle().Subject;
        entry.OccurredAt.Should().Be(Now);
        entry.ActorId.Should().Be(AdminId);
        entry.ActorRole.Should().Be(AuditActorRole.Admin);
        entry.Action.Should().Be(AuditAction.PickupPointCreated);
        entry.TargetType.Should().Be(AuditTargetType.PickupPoint);
        entry.TargetId.Should().Be(result.Value.Id.ToString());
        entry.Details.Should().Be("name='Biblioteca Centrală'; kind=Library; isActive=true");
    }

    [Fact]
    public async Task Given_InactivePoint_When_Creating_Then_RecordsIsActiveFalse()
    {
        var auditLog = new FakeAuditLogRepository();
        var handler = BuildHandler(new FakePickupPointRepository(), auditLog);

        var result = await handler.HandleAsync(
            new CreatePickupPointCommand("Căminul 1", PickupPointKind.Dorm, 45.75, 21.23, false, AdminId),
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        auditLog.Items.Should().ContainSingle().Which.Details.Should().Be("name='Căminul 1'; kind=Dorm; isActive=false");
    }

    [Fact]
    public async Task Given_MissingKind_When_Creating_Then_RecordsNothing()
    {
        var auditLog = new FakeAuditLogRepository();
        var handler = BuildHandler(new FakePickupPointRepository(), auditLog);

        var result = await handler.HandleAsync(
            new CreatePickupPointCommand("Library", null, 45.75, 21.23, true, AdminId), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("PickupPoint.KindRequired");
        auditLog.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_InvalidLatitude_When_Creating_Then_RecordsNothing()
    {
        var auditLog = new FakeAuditLogRepository();
        var handler = BuildHandler(new FakePickupPointRepository(), auditLog);

        var result = await handler.HandleAsync(
            new CreatePickupPointCommand("Library", PickupPointKind.Library, 91.0, 21.23, true, AdminId), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("PickupPoint.LatitudeInvalid");
        auditLog.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_RepositoryRejectsId_When_Creating_Then_RecordsNothing()
    {
        var points = new FakePickupPointRepository { RejectAdd = true };
        var auditLog = new FakeAuditLogRepository();
        var handler = BuildHandler(points, auditLog);

        var result = await handler.HandleAsync(
            new CreatePickupPointCommand("Library", PickupPointKind.Library, 45.75, 21.23, true, AdminId), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("PickupPoint.Duplicate");
        auditLog.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_EmptyAdminId_When_Creating_Then_StoresAndRecordsNothing()
    {
        var points = new FakePickupPointRepository();
        var auditLog = new FakeAuditLogRepository();
        var handler = BuildHandler(points, auditLog);

        var result = await handler.HandleAsync(
            new CreatePickupPointCommand("Library", PickupPointKind.Library, 45.75, 21.23, true, Guid.Empty), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        points.Items.Should().ContainSingle();
        auditLog.Items.Should().BeEmpty();
    }
}
