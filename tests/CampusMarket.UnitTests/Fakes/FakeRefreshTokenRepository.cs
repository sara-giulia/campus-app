using CampusMarket.Api.Domain.Members;

namespace CampusMarket.UnitTests.Fakes;

public sealed class FakeRefreshTokenRepository : IRefreshTokenRepository
{
    public Dictionary<Guid, RefreshToken> Items { get; } = new();

    public int UpdateCount { get; private set; }

    public void Add(RefreshToken refreshToken)
    {
        Items[refreshToken.Id] = refreshToken;
    }

    public Task<RefreshToken?> GetByHashAsync(string tokenHash, CancellationToken ct = default)
    {
        var refreshToken = Items.Values.FirstOrDefault(t => t.TokenHash == tokenHash);
        return Task.FromResult(refreshToken);
    }

    public void Update(RefreshToken refreshToken)
    {
        Items[refreshToken.Id] = refreshToken;
        UpdateCount++;
    }

    public int TryRevokeCount { get; private set; }

    // Runs at the start of TryRevokeAsync: a test lets "another request" rotate the token first.
    public Action? BeforeTryRevoke { get; set; }

    // Like the conditional update: only a token that is not revoked yet changes.
    public Task<bool> TryRevokeAsync(Guid tokenId, DateTimeOffset now, CancellationToken ct = default)
    {
        TryRevokeCount++;
        BeforeTryRevoke?.Invoke();
        if (!Items.TryGetValue(tokenId, out var token) || token.RevokedAt is not null)
            return Task.FromResult(false);

        token.Revoke(now);
        return Task.FromResult(true);
    }

    public Task<List<RefreshToken>> GetActiveByMemberAsync(
        Guid memberId, DateTimeOffset now, CancellationToken ct = default)
    {
        var active = Items.Values
            .Where(t => t.MemberId == memberId && t.IsActive(now))
            .ToList();
        return Task.FromResult(active);
    }

    public Task<bool> ExistsCreatedAtAsync(
        Guid memberId, DateTimeOffset createdAt, CancellationToken ct = default) =>
        Task.FromResult(Items.Values.Any(t => t.MemberId == memberId && t.CreatedAt == createdAt));
}
