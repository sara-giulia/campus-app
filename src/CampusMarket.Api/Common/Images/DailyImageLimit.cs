using Microsoft.Extensions.Options;

namespace CampusMarket.Api.Common.Images;

// How many calls to the image model are left today (ImageGeneration:DailyLimit, per UTC day). A singleton:
// every call is counted when it is made, also one that fails, and a deleted illustration (the seller added
// a real photo) does not give its place back, so the free allowance of the API is never passed. The count
// of a day starts from the model images saved since its start (StartDay), so a restart, which Render does
// often on the free plan, does not reset it.
public sealed class DailyImageLimit(IOptions<ImageGenerationOptions> options)
{
    private readonly Lock _lock = new();
    private DateTimeOffset? _day;
    private int _used;

    // 00:00 UTC of the day of `now`, the day Cloudflare's free allowance resets.
    public static DateTimeOffset StartOfDay(DateTimeOffset now) => new(now.UtcDateTime.Date, TimeSpan.Zero);

    // True when the count of this day has not been started yet (first call of the day or after a restart).
    public bool NeedsStart(DateTimeOffset day)
    {
        lock (_lock)
            return _day != day;
    }

    // Starts the day with the model images already made in it; nothing changes when it is already started.
    public void StartDay(DateTimeOffset day, int alreadyMade)
    {
        lock (_lock)
        {
            if (_day == day)
                return;

            _day = day;
            _used = alreadyMade;
        }
    }

    // Takes one call from today's limit; false when none is left (the API must not be called).
    public bool TryUse()
    {
        lock (_lock)
        {
            if (_used >= options.Value.DailyLimit)
                return false;

            _used++;
            return true;
        }
    }
}
