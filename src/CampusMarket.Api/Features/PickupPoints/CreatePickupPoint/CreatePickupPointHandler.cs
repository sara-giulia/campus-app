using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Domain.AuditLog;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.PickupPoints;

namespace CampusMarket.Api.Features.PickupPoints.CreatePickupPoint;

public sealed class CreatePickupPointHandler(
    IPickupPointRepository repository,
    IAuditLogRepository auditLog,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
    : ICommandHandler<CreatePickupPointCommand, CreatePickupPointResponse>
{
    public async Task<Result<CreatePickupPointResponse>> HandleAsync(
        CreatePickupPointCommand command, CancellationToken ct)
    {
        if (command.Kind is not { } kind)
            return Result<CreatePickupPointResponse>.Failure(
                Error.Validation("PickupPoint.KindRequired", "Kind is required."));

        var now = timeProvider.GetUtcNow();
        var created = PickupPoint.Create(
            command.Name, kind, command.Latitude, command.Longitude,
            now, command.IsActive);

        if (created.IsFailure)
            return Result<CreatePickupPointResponse>.Failure(created.Error);

        var point = created.Value;

        var added = await repository.AddAsync(point, ct);
        if (!added)
            return Result<CreatePickupPointResponse>.Failure(
                Error.Conflict("PickupPoint.Duplicate", $"A pickup point with id '{point.Id}' already exists."));

        auditLog.AddIfValid(AuditEntry.Create(new AuditEntry.NewAuditEntry(
            now, command.AdminId, AuditActorRole.Admin, AuditAction.PickupPointCreated,
            AuditTargetType.PickupPoint, point.Id.ToString(),
            $"name='{point.Name}'; kind={point.Kind}; isActive={(point.IsActive ? "true" : "false")}")));

        await unitOfWork.CommitAsync(ct);

        return CreatePickupPointResponse.From(point);
    }
}
