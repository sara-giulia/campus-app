using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.PickupPoints;

namespace CampusMarket.Api.Features.PickupPoints.UpdatePickupPoint;

public sealed class UpdatePickupPointHandler(
    IPickupPointRepository repository,
    IUnitOfWork unitOfWork)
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

        var updated = point.Update(command.Name, kind, command.Latitude, command.Longitude, isActive);
        if (updated.IsFailure)
            return Result<Guid>.Failure(updated.Error);

        repository.Update(point);
        await unitOfWork.CommitAsync(ct);

        return point.Id;
    }
}
