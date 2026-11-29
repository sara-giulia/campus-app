using CampusMarket.Api.Domain.Common;

namespace CampusMarket.Api.Common.Auth;

// Verifies a Google ID token (signature, audience against the configured Client ID,
// issuer, expiry and that the email is marked verified) and returns the claims the
// Google sign-in handler needs. Every failure maps to the same validation error, so
// the answer never leaks which part of the token was wrong.
public interface IGoogleIdTokenVerifier
{
    Task<Result<GoogleTokenPayload>> VerifyAsync(string idToken, CancellationToken ct);
}

public sealed record GoogleTokenPayload(string Subject, string Email, string Name);
