namespace CampusMarket.Api.Domain.Members;

public interface IRefreshTokenRepository
{
    /// Adds a new refresh token. It is saved by IUnitOfWork.CommitAsync.
    void Add(RefreshToken refreshToken);

    /// Returns the token with this SHA-256 hash, or null if there is none.
    Task<RefreshToken?> GetByHashAsync(string tokenHash, CancellationToken ct = default);

    /// Saves the changes of a token loaded with GetByHashAsync (for example after Revoke)
    void Update(RefreshToken refreshToken);

    /// Revokes the token at once with a conditional update (only if it is not revoked yet), outside of
    /// IUnitOfWork.CommitAsync. True only when exactly one row changed, so of two concurrent rotations of the
    /// same token only one wins.
    Task<bool> TryRevokeAsync(Guid tokenId, DateTimeOffset now, CancellationToken ct = default);

    /// Returns every active (not revoked, not expired) refresh token of the
    /// member, so the caller can revoke them when the password changes.
    Task<List<RefreshToken>> GetActiveByMemberAsync(Guid memberId, DateTimeOffset now, CancellationToken ct = default);

    /// True when a token of the member was created at exactly this instant. Used to
    /// tell a rotated token (replaced when it was revoked) from one only revoked.
    Task<bool> ExistsCreatedAtAsync(Guid memberId, DateTimeOffset createdAt, CancellationToken ct = default);
}