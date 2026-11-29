namespace CampusMarket.Api.Infrastructure.Auth;

// Google sign-in settings. Only ClientId is strictly needed to verify an ID token
// (its audience must match this Client ID). ClientSecret is kept for the server-side
// OAuth 2.0 authorization-code exchange and is read only from the Google__ClientSecret
// environment variable in CampusMarketSetup, never from appsettings.*.json, so a copy
// of the committed configuration cannot be used to impersonate the application.
// RedirectUri lists the allowed callback URLs (one for local development and one for
// the Render deployment). Both are kept here only to document the OAuth configuration;
// the ID-token flow used by POST /auth/google does not consume them.
public sealed class GoogleOptions
{
    public const string SectionName = "Google";

    public string ClientId { get; init; } = string.Empty;
    public string ClientSecret { get; init; } = string.Empty;
    public IReadOnlyList<string> RedirectUris { get; init; } = [];
}
