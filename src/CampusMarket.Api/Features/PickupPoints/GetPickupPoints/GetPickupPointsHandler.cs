using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.PickupPoints;

namespace CampusMarket.Api.Features.PickupPoints.GetPickupPoints;

public sealed class GetPickupPointsHandler(IPickupPointRepository repository)
    : IQueryHandler<GetPickupPointsQuery, GetPickupPointsResponse>
{
    public async Task<Result<GetPickupPointsResponse>> HandleAsync(
        GetPickupPointsQuery query, CancellationToken ct)
    {
        var points = await repository.GetAllAsync(activeOnly: !query.IncludeInactive, ct);

        var items = points.Select(GetPickupPointsItem.From).ToList();

        return new GetPickupPointsResponse(items, items.Count);
    }
}
