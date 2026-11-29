using CampusMarket.Api.Common.CQRS;

namespace CampusMarket.Api.Features.Auth.TwoFactor;

// The returned Guid is the challenge id, same shape as LogoutCommand: the endpoint ignores it
// (NoContent). The handler also returns it when a stranger sends an unknown id (same answer as
// a real resend), so the response never tells whether the challenge existed.
public sealed record ResendTwoFactorCodeCommand(Guid ChallengeId) : ICommand<Guid>;
