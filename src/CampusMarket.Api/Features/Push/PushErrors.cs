using CampusMarket.Api.Domain.Common;

namespace CampusMarket.Api.Features.Push;

public static class PushErrors
{
    public static Error NotConfigured() =>
        Error.Unavailable("Push.NotConfigured", "Push notifications are not configured on this server.");
}
