namespace CampusMarket.Api.Features.Auth.TwoFactor;

public sealed record ResendTwoFactorCodeRequest(Guid ChallengeId);
