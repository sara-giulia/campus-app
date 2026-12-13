using CampusMarket.Api.Domain.Listings;
using Microsoft.AspNetCore.Mvc;

namespace CampusMarket.Api.Features.Listings.GetListings;

/// <summary>
/// The query string of GET /api/v1/listings. Every field is optional.
/// </summary>
/// <remarks>
/// The explicit <see cref="FromQueryAttribute.Name"/> keeps the names the OpenAPI document publishes in
/// camelCase (<c>minPrice</c>, <c>pageSize</c>, ...); without it [AsParameters] would publish the property
/// names (<c>MinPrice</c>). Binding itself is case-insensitive either way.
/// </remarks>
public sealed record GetListingsRequest(
    [FromQuery(Name = "category")] Category? Category,
    [FromQuery(Name = "minPrice")] decimal? MinPrice,
    [FromQuery(Name = "maxPrice")] decimal? MaxPrice,
    [FromQuery(Name = "search")] string? Search,
    [FromQuery(Name = "condition")] Condition? Condition,
    [FromQuery(Name = "sort")] string? Sort,
    [FromQuery(Name = "page")] int? Page,
    [FromQuery(Name = "pageSize")] int? PageSize,
    [FromQuery(Name = "lang")] string? Lang,
    [FromQuery(Name = "pickupPointId")] Guid? PickupPointId);
