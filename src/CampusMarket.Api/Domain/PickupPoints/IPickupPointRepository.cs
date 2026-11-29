namespace CampusMarket.Api.Domain.PickupPoints;

public interface IPickupPointRepository
{
    /// <summary>
    /// Returns all pickup points ordered by name. Set <paramref name="activeOnly"/>
    /// to true from public callers that must not see deactivated points.
    /// </summary>
    Task<IReadOnlyList<PickupPoint>> GetAllAsync(bool activeOnly, CancellationToken ct = default);

    /// <summary>
    /// Returns the pickup point, or null when it does not exist.
    /// </summary>
    Task<PickupPoint?> GetByIdAsync(Guid id, CancellationToken ct = default);

    /// <summary>
    /// Adds a new pickup point. Returns false when the id is already stored
    /// (the caller then answers Conflict).
    /// </summary>
    Task<bool> AddAsync(PickupPoint pickupPoint, CancellationToken ct = default);

    /// <summary>
    /// Saves the changes of a pickup point. Usage: load it with GetByIdAsync
    /// first, call Update, then CommitAsync on the unit of work.
    /// </summary>
    void Update(PickupPoint pickupPoint);
}
