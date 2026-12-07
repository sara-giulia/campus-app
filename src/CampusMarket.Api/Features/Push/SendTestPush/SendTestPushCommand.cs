using CampusMarket.Api.Common.CQRS;

namespace CampusMarket.Api.Features.Push.SendTestPush;

public sealed record SendTestPushCommand(Guid MemberId) : ICommand<PushDelivery>;
