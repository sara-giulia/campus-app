namespace CampusMarket.Api.Domain.Offers;

public interface IOfferRepository
{
    /// <summary>
    /// Adds a new offer. Saved by IUnitOfWork.CommitAsync.
    /// </summary>
    void Add(Offer offer);

    /// <summary>
    /// The offer, or null. It is tracked, so changes to it are saved by IUnitOfWork.CommitAsync.
    /// </summary>
    Task<Offer?> GetByIdAsync(Guid id, CancellationToken ct = default);

    /// <summary>
    /// True when the buyer already has a Pending offer (from either side) on this listing.
    /// </summary>
    Task<bool> HasPendingAsync(Guid listingId, Guid buyerId, CancellationToken ct = default);

    /// <summary>
    /// Every Pending offer on the listing, all buyers, tracked (accepting one closes the others).
    /// </summary>
    Task<IReadOnlyList<Offer>> GetPendingForListingAsync(Guid listingId, CancellationToken ct = default);

    /// <summary>
    /// A snapshot of the offers between this buyer and the seller of this listing (their conversation),
    /// the oldest first.
    /// </summary>
    Task<IReadOnlyList<Offer>> GetForConversationAsync(Guid listingId, Guid buyerId, CancellationToken ct = default);

    /// <summary>
    /// Every Pending offer between the two members, on any listing, whichever of them is the buyer; tracked.
    /// </summary>
    Task<IReadOnlyList<Offer>> GetPendingBetweenAsync(Guid memberId, Guid otherId, CancellationToken ct = default);

    /// <summary>
    /// Every Pending offer where the member is the buyer or the seller, on any listing; tracked.
    /// </summary>
    Task<IReadOnlyList<Offer>> GetPendingForMemberAsync(Guid memberId, CancellationToken ct = default);

    /// <summary>
    /// The buyer's own offers that were turned down at or after "since": rejected by the seller, or closed
    /// because the listing was reserved for someone else, a block or a suspension. Snapshot, newest first.
    /// </summary>
    Task<IReadOnlyList<Offer>> GetLostByBuyerAsync(Guid buyerId, DateTimeOffset since, CancellationToken ct = default);
}
