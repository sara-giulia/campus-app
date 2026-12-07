using CampusMarket.Api.Common.CQRS;

namespace CampusMarket.Api.Features.Push.SubscribePush;

// The member comes from the token.
public sealed record SubscribePushCommand(Guid MemberId, string? Endpoint, string? P256dh, string? Auth) : ICommand<Guid>;
