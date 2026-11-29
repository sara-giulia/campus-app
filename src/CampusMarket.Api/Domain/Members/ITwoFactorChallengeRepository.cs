namespace CampusMarket.Api.Domain.Members;

public interface ITwoFactorChallengeRepository
{
    /// Adds a new challenge. Saved by the next IUnitOfWork.CommitAsync.
    void Add(TwoFactorChallenge challenge);

    /// Returns the challenge with this id, or null if there is none.
    Task<TwoFactorChallenge?> GetByIdAsync(Guid id, CancellationToken ct = default);

    /// Saves the changes of a challenge loaded with GetByIdAsync (after TryConsume or Resend).
    void Update(TwoFactorChallenge challenge);
}
