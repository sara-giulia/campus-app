using CampusMarket.Api.Common.CQRS;

namespace CampusMarket.Api.Features.Members.UpdateMyTwoFactor;

public sealed record UpdateMyTwoFactorCommand(Guid MemberId, bool Enabled, string CurrentPassword) : ICommand<Guid>;
