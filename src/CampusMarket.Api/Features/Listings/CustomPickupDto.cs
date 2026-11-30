using CampusMarket.Api.Domain.Listings;

namespace CampusMarket.Api.Features.Listings;

// The shape the API uses for a seller-chosen handoff location, both ways: the request layer sends
// it in Create/Update, and the response layer returns it next to PickupPointId so buyers can show
// the handoff location on a map just like an admin-managed pickup point.
public sealed record CustomPickupDto(double Latitude, double Longitude, string Label)
{
    public static CustomPickupDto? From(CustomPickup? value) =>
        value is null ? null : new CustomPickupDto(value.Latitude, value.Longitude, value.Label);
}
