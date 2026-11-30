using CampusMarket.Api.Domain.Common;

namespace CampusMarket.Api.Domain.Listings;

// A seller-chosen handoff location, used when the seller does not pick one of the admin-managed
// pickup points. Stored on the listing as an alternative to PickupPointId; a listing never has
// both. The label is pre-filled by the frontend from a reverse geocode and the seller can edit it.
public sealed class CustomPickup
{
    public const int MaxLabelLength = 150;

    public double Latitude { get; }
    public double Longitude { get; }
    public string Label { get; }

    private CustomPickup(double latitude, double longitude, string label)
    {
        Latitude = latitude;
        Longitude = longitude;
        Label = label;
    }

    public static Result<CustomPickup> Create(double latitude, double longitude, string? label)
    {
        if (double.IsNaN(latitude) || double.IsInfinity(latitude) || latitude is < -90 or > 90)
            return Result<CustomPickup>.Failure(
                Error.Validation("CustomPickup.LatitudeInvalid", "Latitude must be between -90 and 90."));
        if (double.IsNaN(longitude) || double.IsInfinity(longitude) || longitude is < -180 or > 180)
            return Result<CustomPickup>.Failure(
                Error.Validation("CustomPickup.LongitudeInvalid", "Longitude must be between -180 and 180."));

        if (string.IsNullOrWhiteSpace(label))
            return Result<CustomPickup>.Failure(
                Error.Validation("CustomPickup.LabelEmpty", "Label must not be empty."));
        var trimmed = label.Trim();
        if (trimmed.Length > MaxLabelLength)
            return Result<CustomPickup>.Failure(
                Error.Validation("CustomPickup.LabelTooLong", $"Label must have at most {MaxLabelLength} characters."));

        return new CustomPickup(latitude, longitude, trimmed);
    }
}
