namespace CampusMarket.Api.Features.Auth.GoogleSignIn;

/// <summary>
/// The JSON body of POST /api/v1/auth/google: the Google ID token minted by the browser
/// Google Identity Services (GSI) library on "Continue with Google". The API verifies it,
/// then either signs the existing CampusMarket member in or auto-creates one with the
/// email in the token.
/// </summary>
public sealed record GoogleSignInRequest(string IdToken);
