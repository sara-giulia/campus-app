using CampusMarket.Api.Common.CQRS;

namespace CampusMarket.Api.Features.WeeklyDigest.UpdateMyWeeklyDigest;

public sealed record UpdateMyWeeklyDigestCommand(Guid MemberId, bool Enabled) : ICommand<Guid>;
