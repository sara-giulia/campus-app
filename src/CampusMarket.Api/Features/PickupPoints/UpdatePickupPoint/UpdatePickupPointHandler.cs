using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Domain.AuditLog;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.PickupPoints;

namespace CampusMarket.Api.Features.PickupPoints.UpdatePickupPoint;

public sealed class UpdatePickupPointHandler(
    IPickupPointRepository repository,
    IAuditLogRepository auditLog,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
    : ICommandHandler<UpdatePickupPointCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(UpdatePickupPointCommand command, CancellationToken ct)
    {
        if (command.Kind is not { } kind)
            return Result<Guid>.Failure(
                Error.Validation("PickupPoint.KindRequired", "Kind is required."));
        if (command.IsActive is not { } isActive)
            return Result<Guid>.Failure(
                Error.Validation("PickupPoint.IsActiveRequired", "isActive is required."));

        var point = await repository.GetByIdAsync(command.Id, ct);
        if (point is null)
            return Result<Guid>.Failure(PickupPoint.NotFound(command.Id));

        var before = (point.Name, point.Kind, point.Latitude, point.Longitude, point.IsActive);

        var updated = point.Update(command.Name, kind, command.Latitude, command.Longitude, isActive);
        if (updated.IsFailure)
            return Result<Guid>.Failure(updated.Error);

        repository.Update(point);
        auditLog.AddIfValid(AuditEntry.Create(new AuditEntry.NewAuditEntry(
            timeProvider.GetUtcNow(), command.AdminId, AuditActorRole.Admin, AuditAction.PickupPointUpdated,
            AuditTargetType.PickupPoint, point.Id.ToString(), Changes(before, point))));
        await unitOfWork.CommitAsync(ct);

        return point.Id;
    }

    // Only what changed; a moved point is recorded as "location changed" (the coordinates are on the point).
    private static string Changes(
        (string Name, PickupPointKind Kind, double Latitude, double Longitude, bool IsActive) before,
        PickupPoint after)
    {
        var changes = new List<string>();
        if (before.Name != after.Name)
            changes.Add($"name: '{before.Name}' -> '{after.Name}'");
        if (before.Kind != after.Kind)
            changes.Add($"kind: {before.Kind} -> {after.Kind}");
        if (!(before.Latitude, before.Longitude).Equals((after.Latitude, after.Longitude)))
            changes.Add("location changed");
        if (before.IsActive != after.IsActive)
            changes.Add($"isActive: {(before.IsActive ? "true" : "false")} -> {(after.IsActive ? "true" : "false")}");

        return changes.Count == 0 ? "no changes" : string.Join("; ", changes);
    }
}
