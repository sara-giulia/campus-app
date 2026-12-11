using System.Text.Json.Serialization;

namespace CampusMarket.Api.Features.Auth.Login;

// Two shapes on the same 200:
//   - the usual (Token, ExpiresAt) when 2FA was not needed, or when the member has just
//     verified the email code (POST /auth/login/verify-code); RefreshToken is not in the JSON, the
//     endpoint puts it in the HttpOnly cookie (RefreshTokenCookie);
//   - (RequiresTwoFactor: true, ChallengeId) when 2FA is required for the member. No tokens are issued
//     yet, the client calls POST /auth/login/verify-code with the code the server emailed.
// Fields never both set at once; the JSON keeps them nullable so each shape stays small.
public sealed record LoginResponse(
    string? Token,
    DateTimeOffset? ExpiresAt,
    [property: JsonIgnore] string? RefreshToken,
    bool RequiresTwoFactor,
    Guid? ChallengeId)
{
    public static LoginResponse WithTokens(string token, DateTimeOffset expiresAt, string refreshToken) =>
        new(token, expiresAt, refreshToken, RequiresTwoFactor: false, ChallengeId: null);

    public static LoginResponse WithChallenge(Guid challengeId) =>
        new(Token: null, ExpiresAt: null, RefreshToken: null, RequiresTwoFactor: true, ChallengeId: challengeId);
}
