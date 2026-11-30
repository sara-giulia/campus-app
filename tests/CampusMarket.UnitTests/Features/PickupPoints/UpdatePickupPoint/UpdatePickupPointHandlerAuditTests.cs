using CampusMarket.Api.Domain.AuditLog;
using CampusMarket.Api.Domain.PickupPoints;
using CampusMarket.Api.Features.PickupPoints.UpdatePickupPoint;
using CampusMarket.UnitTests.Fakes;

namespace CampusMarket.UnitTests.Features.PickupPoints.UpdatePickupPoint;

public class UpdatePickupPointHandlerAuditTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid AdminId = new("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid UnknownPointId = new("44444444-4444-4444-4444-444444444444");

    private static UpdatePickupPointHandler BuildHandler(FakePickupPointRepository points, FakeAuditLogRepository auditLog) =>
        new(points, auditLog, new FakeUnitOfWork(), new FixedTimeProvider(Now));

    private static async Task<string?> UpdateAndGetDetailsAsync(UpdatePickupPointCommand command, FakePickupPointRepository points)
    {
        var auditLog = new FakeAuditLogRepository();
        await BuildHandler(points, auditLog).HandleAsync(command, CancellationToken.None);
        return auditLog.Items.Single().Details;
    }

    [Fact]
    public async Task Given_NewName_When_Updating_Then_RecordsPickupPointUpdatedWithTheNameChange()
    {
        var points = new FakePickupPointRepository();
        var id = points.Seed("Old", PickupPointKind.Dorm, 45.0, 21.0, isActive: true);
        var auditLog = new FakeAuditLogRepository();
        var handler = BuildHandler(points, auditLog);

        var result = await handler.HandleAsync(
            new UpdatePickupPointCommand(id, "  New  ", PickupPointKind.Dorm, 45.0, 21.0, true, AdminId), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        var entry = auditLog.Items.Should().ContainSingle().Subject;
        entry.OccurredAt.Should().Be(Now);
        entry.ActorId.Should().Be(AdminId);
        entry.ActorRole.Should().Be(AuditActorRole.Admin);
        entry.Action.Should().Be(AuditAction.PickupPointUpdated);
        entry.TargetType.Should().Be(AuditTargetType.PickupPoint);
        entry.TargetId.Should().Be(id.ToString());
        entry.Details.Should().Be("name: 'Old' -> 'New'");
    }

    [Fact]
    public async Task Given_NewKind_When_Updating_Then_RecordsTheKindChange()
    {
        var points = new FakePickupPointRepository();
        var id = points.Seed("Old", PickupPointKind.Dorm, 45.0, 21.0, isActive: true);

        var details = await UpdateAndGetDetailsAsync(
            new UpdatePickupPointCommand(id, "Old", PickupPointKind.Library, 45.0, 21.0, true, AdminId), points);

        details.Should().Be("kind: Dorm -> Library");
    }

    [Fact]
    public async Task Given_NewLatitudeOnly_When_Updating_Then_RecordsLocationChanged()
    {
        var points = new FakePickupPointRepository();
        var id = points.Seed("Old", PickupPointKind.Dorm, 45.0, 21.0, isActive: true);

        var details = await UpdateAndGetDetailsAsync(
            new UpdatePickupPointCommand(id, "Old", PickupPointKind.Dorm, 45.5, 21.0, true, AdminId), points);

        details.Should().Be("location changed");
    }

    [Fact]
    public async Task Given_NewLongitudeOnly_When_Updating_Then_RecordsLocationChanged()
    {
        var points = new FakePickupPointRepository();
        var id = points.Seed("Old", PickupPointKind.Dorm, 45.0, 21.0, isActive: true);

        var details = await UpdateAndGetDetailsAsync(
            new UpdatePickupPointCommand(id, "Old", PickupPointKind.Dorm, 45.0, 21.5, true, AdminId), points);

        details.Should().Be("location changed");
    }

    [Fact]
    public async Task Given_ActivePoint_When_Deactivating_Then_RecordsIsActiveTrueToFalse()
    {
        var points = new FakePickupPointRepository();
        var id = points.Seed("Old", PickupPointKind.Dorm, 45.0, 21.0, isActive: true);

        var details = await UpdateAndGetDetailsAsync(
            new UpdatePickupPointCommand(id, "Old", PickupPointKind.Dorm, 45.0, 21.0, false, AdminId), points);

        details.Should().Be("isActive: true -> false");
    }

    [Fact]
    public async Task Given_InactivePoint_When_Reactivating_Then_RecordsIsActiveFalseToTrue()
    {
        var points = new FakePickupPointRepository();
        var id = points.Seed("Old", PickupPointKind.Dorm, 45.0, 21.0, isActive: false);

        var details = await UpdateAndGetDetailsAsync(
            new UpdatePickupPointCommand(id, "Old", PickupPointKind.Dorm, 45.0, 21.0, true, AdminId), points);

        details.Should().Be("isActive: false -> true");
    }

    [Fact]
    public async Task Given_EveryValueChanged_When_Updating_Then_RecordsAllChangesInOrder()
    {
        var points = new FakePickupPointRepository();
        var id = points.Seed("Old", PickupPointKind.Dorm, 45.0, 21.0, isActive: true);

        var details = await UpdateAndGetDetailsAsync(
            new UpdatePickupPointCommand(id, "New", PickupPointKind.Faculty, 46.0, 22.0, false, AdminId), points);

        details.Should().Be("name: 'Old' -> 'New'; kind: Dorm -> Faculty; location changed; isActive: true -> false");
    }

    [Fact]
    public async Task Given_SameValues_When_Updating_Then_RecordsNoChanges()
    {
        var points = new FakePickupPointRepository();
        var id = points.Seed("Old", PickupPointKind.Dorm, 45.0, 21.0, isActive: true);

        var details = await UpdateAndGetDetailsAsync(
            new UpdatePickupPointCommand(id, "Old", PickupPointKind.Dorm, 45.0, 21.0, true, AdminId), points);

        details.Should().Be("no changes");
    }

    [Fact]
    public async Task Given_MissingKind_When_Updating_Then_RecordsNothing()
    {
        var points = new FakePickupPointRepository();
        var id = points.Seed();
        var auditLog = new FakeAuditLogRepository();
        var handler = BuildHandler(points, auditLog);

        var result = await handler.HandleAsync(
            new UpdatePickupPointCommand(id, "New", null, 45.0, 21.0, true, AdminId), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("PickupPoint.KindRequired");
        auditLog.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_MissingIsActive_When_Updating_Then_RecordsNothing()
    {
        var points = new FakePickupPointRepository();
        var id = points.Seed();
        var auditLog = new FakeAuditLogRepository();
        var handler = BuildHandler(points, auditLog);

        var result = await handler.HandleAsync(
            new UpdatePickupPointCommand(id, "New", PickupPointKind.Library, 45.0, 21.0, null, AdminId), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("PickupPoint.IsActiveRequired");
        auditLog.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_UnknownPoint_When_Updating_Then_RecordsNothing()
    {
        var auditLog = new FakeAuditLogRepository();
        var handler = BuildHandler(new FakePickupPointRepository(), auditLog);

        var result = await handler.HandleAsync(
            new UpdatePickupPointCommand(UnknownPointId, "New", PickupPointKind.Library, 45.0, 21.0, true, AdminId),
            CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("PickupPoint.NotFound");
        auditLog.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_InvalidLatitude_When_Updating_Then_RecordsNothing()
    {
        var points = new FakePickupPointRepository();
        var id = points.Seed();
        var auditLog = new FakeAuditLogRepository();
        var handler = BuildHandler(points, auditLog);

        var result = await handler.HandleAsync(
            new UpdatePickupPointCommand(id, "New", PickupPointKind.Library, 200.0, 21.0, true, AdminId), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("PickupPoint.LatitudeInvalid");
        auditLog.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_EmptyAdminId_When_Updating_Then_UpdatesAndRecordsNothing()
    {
        var points = new FakePickupPointRepository();
        var id = points.Seed("Old");
        var auditLog = new FakeAuditLogRepository();
        var handler = BuildHandler(points, auditLog);

        var result = await handler.HandleAsync(
            new UpdatePickupPointCommand(id, "New", PickupPointKind.Library, 45.75, 21.23, true, Guid.Empty), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        points.Items[id].Name.Should().Be("New");
        auditLog.Items.Should().BeEmpty();
    }
}
