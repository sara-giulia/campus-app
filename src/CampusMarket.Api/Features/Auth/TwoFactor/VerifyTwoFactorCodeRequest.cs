namespace CampusMarket.Api.Features.Auth.TwoFactor;

// The JSON body of POST /api/v1/auth/login/verify-code.
public sealed record VerifyTwoFactorCodeRequest(Guid ChallengeId, string Code);
