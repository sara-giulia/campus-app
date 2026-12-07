using CampusMarket.Api.Common.CQRS;

namespace CampusMarket.Api.Features.Push.UnsubscribePush;

public sealed record UnsubscribePushCommand(Guid MemberId, string? Endpoint) : ICommand<bool>;
