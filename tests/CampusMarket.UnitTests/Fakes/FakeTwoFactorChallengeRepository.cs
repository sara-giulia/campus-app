using CampusMarket.Api.Domain.Members;

namespace CampusMarket.UnitTests.Fakes;

public sealed class FakeTwoFactorChallengeRepository : ITwoFactorChallengeRepository
{
    public Dictionary<Guid, TwoFactorChallenge> Items { get; } = new();

    public int UpdateCount { get; private set; }

    public void Add(TwoFactorChallenge challenge)
    {
        Items[challenge.Id] = challenge;
    }

    public Task<TwoFactorChallenge?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        Items.TryGetValue(id, out var challenge);
        return Task.FromResult(challenge);
    }

    public void Update(TwoFactorChallenge challenge)
    {
        Items[challenge.Id] = challenge;
        UpdateCount++;
    }
}
