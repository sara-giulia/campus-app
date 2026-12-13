using System.Threading.Channels;
using CampusMarket.Api.Common.Translation;
using Microsoft.Extensions.Options;

namespace CampusMarket.Api.Infrastructure.Translation;

// The listing ids waiting for a translation, in memory: one reader (TranslationService), many writers
// (every publish and update). An id lost at a restart is not a problem: the translation is also made
// when someone asks for it.
public sealed class TranslationQueue(IOptions<TranslationOptions> options) : ITranslationQueue
{
    private readonly Channel<Guid> _channel = Channel.CreateUnbounded<Guid>(new UnboundedChannelOptions { SingleReader = true });

    public void Enqueue(Guid listingId)
    {
        if (options.Value.IsBackgroundEnabled)
            _channel.Writer.TryWrite(listingId);
    }

    public IAsyncEnumerable<Guid> ReadAllAsync() => _channel.Reader.ReadAllAsync();

    public void Complete() => _channel.Writer.TryComplete();
}
