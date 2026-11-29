using CampusMarket.Api.Domain.Members;
using Microsoft.EntityFrameworkCore;

namespace CampusMarket.Api.Infrastructure.Persistence;

public sealed class EfTwoFactorChallengeRepository(CampusMarketDbContext db) : ITwoFactorChallengeRepository
{
    public void Add(TwoFactorChallenge challenge) => db.TwoFactorChallenges.Add(challenge);

    public Task<TwoFactorChallenge?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        db.TwoFactorChallenges.FirstOrDefaultAsync(c => c.Id == id, ct);

    public void Update(TwoFactorChallenge challenge) => db.TwoFactorChallenges.Update(challenge);
}
