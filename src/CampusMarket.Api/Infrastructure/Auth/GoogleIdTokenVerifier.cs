using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using CampusMarket.Api.Common.Auth;
using CampusMarket.Api.Domain.Common;
using Microsoft.Extensions.Options;

namespace CampusMarket.Api.Infrastructure.Auth;

// Production Google ID-token verifier. Calls Google's tokeninfo endpoint
// (https://oauth2.googleapis.com/tokeninfo?id_token=...), which validates the
// token's signature and expiry for us, then checks that the audience matches the
// configured Client ID, that the issuer is Google and that the email is marked
// verified. Every failure maps to the same Auth.InvalidGoogleToken validation error,
// so the answer never says which part was wrong. The HttpClient is injected by
// AddHttpClient<IGoogleIdTokenVerifier, GoogleIdTokenVerifier> so tests can swap
// the inner message handler for a stub without reaching Google.
public sealed partial class GoogleIdTokenVerifier(
    HttpClient httpClient,
    IOptions<GoogleOptions> options,
    TimeProvider timeProvider,
    ILogger<GoogleIdTokenVerifier> logger) : IGoogleIdTokenVerifier
{
    internal const string TokenInfoPath = "tokeninfo";
    private const string IssuerWithScheme = "https://accounts.google.com";
    private const string IssuerWithoutScheme = "accounts.google.com";
    private const string VerifiedEmailValue = "true";

    private static readonly Error InvalidToken =
        Error.Validation("Auth.InvalidGoogleToken", "The Google sign-in token is not valid.");

    public async Task<Result<GoogleTokenPayload>> VerifyAsync(string idToken, CancellationToken ct)
    {
        var clientId = options.Value.ClientId;
        if (string.IsNullOrWhiteSpace(clientId) || string.IsNullOrWhiteSpace(idToken))
            return Result<GoogleTokenPayload>.Failure(InvalidToken);

        TokenInfoResponse? body;
        try
        {
            using var response = await httpClient.GetAsync(
                $"{TokenInfoPath}?id_token={Uri.EscapeDataString(idToken)}", ct);
            if (!response.IsSuccessStatusCode)
            {
                LogRejected(logger, (int)response.StatusCode);
                return Result<GoogleTokenPayload>.Failure(InvalidToken);
            }

            body = await response.Content.ReadFromJsonAsync<TokenInfoResponse>(ct);
        }
        catch (HttpRequestException ex)
        {
            LogNetworkFailure(logger, ex);
            return Result<GoogleTokenPayload>.Failure(InvalidToken);
        }

        if (body is null)
            return Result<GoogleTokenPayload>.Failure(InvalidToken);

        if (!string.Equals(body.Audience, clientId, StringComparison.Ordinal))
            return Result<GoogleTokenPayload>.Failure(InvalidToken);

        if (!string.Equals(body.Issuer, IssuerWithScheme, StringComparison.Ordinal)
            && !string.Equals(body.Issuer, IssuerWithoutScheme, StringComparison.Ordinal))
            return Result<GoogleTokenPayload>.Failure(InvalidToken);

        if (!string.Equals(body.EmailVerified, VerifiedEmailValue, StringComparison.OrdinalIgnoreCase))
            return Result<GoogleTokenPayload>.Failure(InvalidToken);

        if (string.IsNullOrWhiteSpace(body.Email) || string.IsNullOrWhiteSpace(body.Subject))
            return Result<GoogleTokenPayload>.Failure(InvalidToken);

        if (!long.TryParse(body.ExpirationSeconds, NumberStyles.Integer, CultureInfo.InvariantCulture, out var expSeconds))
            return Result<GoogleTokenPayload>.Failure(InvalidToken);

        var now = timeProvider.GetUtcNow();
        if (DateTimeOffset.FromUnixTimeSeconds(expSeconds) <= now)
            return Result<GoogleTokenPayload>.Failure(InvalidToken);

        return new GoogleTokenPayload(body.Subject, body.Email, body.Name ?? string.Empty);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Google tokeninfo rejected the ID token with status {StatusCode}")]
    private static partial void LogRejected(ILogger logger, int statusCode);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Google tokeninfo request failed")]
    private static partial void LogNetworkFailure(ILogger logger, Exception exception);

    // Google's tokeninfo serializes numeric claims (exp, iat, aud when numeric) as JSON strings.
    // Kept internal so the unit tests can drive the stub HttpMessageHandler with the same shape.
    internal sealed record TokenInfoResponse(
        [property: JsonPropertyName("aud")] string? Audience,
        [property: JsonPropertyName("iss")] string? Issuer,
        [property: JsonPropertyName("sub")] string? Subject,
        [property: JsonPropertyName("email")] string? Email,
        [property: JsonPropertyName("email_verified")] string? EmailVerified,
        [property: JsonPropertyName("name")] string? Name,
        [property: JsonPropertyName("exp")] string? ExpirationSeconds);
}
