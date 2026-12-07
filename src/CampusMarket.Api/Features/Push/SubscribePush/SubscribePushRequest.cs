namespace CampusMarket.Api.Features.Push.SubscribePush;

public sealed record SubscribePushRequest(string? Endpoint, string? P256dh, string? Auth);
