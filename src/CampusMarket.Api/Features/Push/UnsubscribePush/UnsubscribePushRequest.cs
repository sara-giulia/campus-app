namespace CampusMarket.Api.Features.Push.UnsubscribePush;

// In the body, not in the URL: URLs end up in logs.
public sealed record UnsubscribePushRequest(string? Endpoint);
