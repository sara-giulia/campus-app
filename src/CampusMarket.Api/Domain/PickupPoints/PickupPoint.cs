using CampusMarket.Api.Domain.Common;

namespace CampusMarket.Api.Domain.PickupPoints;

/// <summary>
/// An admin-managed public pickup point on campus (a dorm, a faculty, the library). A seller
/// chooses one when publishing a listing, so the handoff happens in a public place and no
/// personal address is shared. Coordinates are shown on the map on the listing page.
/// </summary>
public sealed class PickupPoint
{
    public const int MaxNameLength = 100;

    public Guid Id { get; private set; }
    // Stryker disable once String : the factory always sets Name, so the default value is never observable
    public string Name { get; private set; } = string.Empty;
    public PickupPointKind Kind { get; private set; }
    public double Latitude { get; private set; }
    public double Longitude { get; private set; }
    public bool IsActive { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    private PickupPoint() { }

    public static Result<PickupPoint> Create(
        string? name,
        PickupPointKind kind,
        double latitude,
        double longitude,
        DateTimeOffset createdAt,
        bool isActive = true)
    {
        var validated = Validate(name, kind, latitude, longitude);
        if (validated.IsFailure)
            return Result<PickupPoint>.Failure(validated.Error);

        return new PickupPoint
        {
            Id = Guid.NewGuid(),
            Name = name!.Trim(),
            Kind = kind,
            Latitude = latitude,
            Longitude = longitude,
            IsActive = isActive,
            CreatedAt = createdAt
        };
    }

    public Result<PickupPoint> Update(
        string? name,
        PickupPointKind kind,
        double latitude,
        double longitude,
        bool isActive)
    {
        var validated = Validate(name, kind, latitude, longitude);
        if (validated.IsFailure)
            return Result<PickupPoint>.Failure(validated.Error);

        Name = name!.Trim();
        Kind = kind;
        Latitude = latitude;
        Longitude = longitude;
        IsActive = isActive;

        return this;
    }

    // Returns null when a listing can reference this point, otherwise the
    // PickupPoint.Inactive error. Listings that already reference an inactive
    // point keep it, only new listings and updates are refused.
    public Error? CheckAcceptsListings() =>
        IsActive
            ? null
            : Error.Validation(
                "PickupPoint.Inactive",
                $"The pickup point '{Name}' is not active, a listing cannot be put in it.");

    public static Error NotFound(Guid id) =>
        Error.NotFound("PickupPoint.NotFound", $"Pickup point '{id}' was not found.");

    private static Result<Unit> Validate(string? name, PickupPointKind kind, double latitude, double longitude)
    {
        if (!Enum.IsDefined(kind))
            return Result<Unit>.Failure(
                Error.Validation("PickupPoint.KindInvalid", "Unknown pickup point kind."));

        if (string.IsNullOrWhiteSpace(name))
            return Result<Unit>.Failure(
                Error.Validation("PickupPoint.NameEmpty", "Name must not be empty."));
        if (name.Trim().Length > MaxNameLength)
            return Result<Unit>.Failure(
                Error.Validation("PickupPoint.NameTooLong", $"Name must have at most {MaxNameLength} characters."));

        if (double.IsNaN(latitude) || double.IsInfinity(latitude) || latitude is < -90 or > 90)
            return Result<Unit>.Failure(
                Error.Validation("PickupPoint.LatitudeInvalid", "Latitude must be between -90 and 90."));
        if (double.IsNaN(longitude) || double.IsInfinity(longitude) || longitude is < -180 or > 180)
            return Result<Unit>.Failure(
                Error.Validation("PickupPoint.LongitudeInvalid", "Longitude must be between -180 and 180."));

        return Result<Unit>.Success(Unit.Value);
    }

    private readonly struct Unit
    {
        public static readonly Unit Value = default;
    }
}
