using CampusMarket.Api.Common.CQRS;

namespace CampusMarket.Api.Features.PickupPoints.GetPickupPoints;

/// <summary>
/// Public callers (search page, listing form) see only active pickup points.
/// Admin callers pass <paramref name="IncludeInactive"/> = true to see all of them.
/// </summary>
public sealed record GetPickupPointsQuery(bool IncludeInactive) : IQuery<GetPickupPointsResponse>;
