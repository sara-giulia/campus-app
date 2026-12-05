using CampusMarket.Api.Common.ML;

namespace CampusMarket.UnitTests.Fakes;

// Stands in for MlModelCatalog: returns the Models the test sets, in that order, and counts the calls.
public sealed class FakeMlModelCatalog : IMlModelCatalog
{
    public List<MlModelStatus> Models { get; } = new();

    public int CallCount { get; private set; }

    public CancellationToken LastToken { get; private set; }

    public Task<IReadOnlyList<MlModelStatus>> GetModelsAsync(CancellationToken ct)
    {
        CallCount++;
        LastToken = ct;
        return Task.FromResult<IReadOnlyList<MlModelStatus>>(Models.ToList());
    }
}
