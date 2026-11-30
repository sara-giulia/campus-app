using CampusMarket.Api.Domain.ModelVersions;
using Microsoft.EntityFrameworkCore;

namespace CampusMarket.Api.Infrastructure.Persistence;

public sealed class EfModelVersionRepository(CampusMarketDbContext db) : IModelVersionRepository
{
    public void Add(ModelVersion version) => db.ModelVersions.Add(version);

    public Task<ModelVersion?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        db.ModelVersions.FirstOrDefaultAsync(v => v.Id == id, ct);

    public Task<ModelVersion?> GetActiveAsync(MlModel model, CancellationToken ct = default) =>
        db.ModelVersions.FirstOrDefaultAsync(v => v.Model == model && v.IsActive, ct);

    public async Task<IReadOnlyList<ModelVersion>> GetByModelAsync(MlModel model, CancellationToken ct = default) =>
        await db.ModelVersions.AsNoTracking()
            .Where(v => v.Model == model)
            .OrderByDescending(v => v.Version)
            .ToListAsync(ct);
}
