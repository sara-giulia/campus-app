using CampusMarket.Api.Domain.ModelVersions;
using Microsoft.EntityFrameworkCore;

namespace CampusMarket.Api.Infrastructure.Persistence;

public sealed class EfModelArtifactRepository(CampusMarketDbContext db) : IModelArtifactRepository
{
    public void Add(ModelArtifact artifact) => db.ModelArtifacts.Add(artifact);

    public async Task<byte[]?> GetContentAsync(Guid versionId, CancellationToken ct = default) =>
        await db.ModelArtifacts.AsNoTracking()
            .Where(a => a.VersionId == versionId)
            .Select(a => a.Content)
            .FirstOrDefaultAsync(ct);
}
