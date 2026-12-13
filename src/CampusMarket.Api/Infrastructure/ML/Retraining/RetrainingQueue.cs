using System.Threading.Channels;

namespace CampusMarket.Api.Infrastructure.ML.Retraining;

// The queue between the start handler and InProcessRetrainingService: capacity 1, because at most one run is open.
public sealed class RetrainingQueue
{
    private readonly Channel<Guid> _channel = Channel.CreateBounded<Guid>(
        new BoundedChannelOptions(1) { SingleReader = true, FullMode = BoundedChannelFullMode.Wait });

    public bool TryEnqueue(Guid runId) => _channel.Writer.TryWrite(runId);

    // The channel is never completed: the read only ends with the cancellation of ct.
    public ValueTask<Guid> ReadAsync(CancellationToken ct) => _channel.Reader.ReadAsync(ct);
}
