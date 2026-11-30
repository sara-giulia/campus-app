using CampusMarket.Api.Common.Images;

namespace CampusMarket.UnitTests.Fakes;

public sealed class FakeImageGenerationQueue : IImageGenerationQueue
{
    public List<Guid> Enqueued { get; } = new();

    public bool IsCompleted { get; private set; }

    public void Enqueue(Guid listingId) => Enqueued.Add(listingId);

    public async IAsyncEnumerable<Guid> ReadAllAsync()
    {
        await Task.CompletedTask;
        yield break;
    }

    public void Complete() => IsCompleted = true;
}
