using System.Security.Cryptography;
using System.Text;
using CampusMarket.Api.Common.Pickup;
using Microsoft.Extensions.Options;

namespace CampusMarket.Api.Infrastructure.Pickup;

// Signs and verifies the HMAC-SHA256 pickup tokens shown as QRs on the seller's page. Token format:
//   {listingId}.{reservationId}.{expiresAtUnixSeconds}.{base64url(signature)}
// where the signature is HMAC-SHA256 over "{listingId}|{reservationId}|{expiresAtUnixSeconds}". The
// token binds the listing + reservation to a short-lived expiration and is checked in constant time to
// keep timing attacks off the table. The configured secret is the single source of truth; a short or
// missing secret fails fast at startup (ValidateCampusMarketProductionConfiguration).
public sealed class PickupTokenService(IOptions<PickupTokenOptions> options) : IPickupTokenService
{
    private const string FailureInvalidFormat = "PickupToken.InvalidFormat";
    private const string FailureInvalidSignature = "PickupToken.InvalidSignature";
    private const string FailureExpired = "PickupToken.Expired";

    private readonly PickupTokenOptions _options = options.Value;

    public PickupTokenIssued Issue(Guid listingId, Guid reservationId, DateTimeOffset issuedAt)
    {
        var expiresAt = issuedAt.AddMinutes(_options.LifetimeMinutes);
        var expUnix = expiresAt.ToUnixTimeSeconds();
        var payload = $"{listingId:N}|{reservationId:N}|{expUnix}";
        var signature = Base64UrlEncode(Sign(payload));
        var token = $"{listingId:N}.{reservationId:N}.{expUnix}.{signature}";
        return new PickupTokenIssued(token, expiresAt);
    }

    public PickupTokenVerification Verify(string token, DateTimeOffset now)
    {
        if (string.IsNullOrEmpty(token))
            return Invalid(FailureInvalidFormat);

        var parts = token.Split('.');
        if (parts.Length != 4)
            return Invalid(FailureInvalidFormat);

        if (!Guid.TryParseExact(parts[0], "N", out var listingId)
            || !Guid.TryParseExact(parts[1], "N", out var reservationId)
            || !long.TryParse(parts[2], out var expUnix))
        {
            return Invalid(FailureInvalidFormat);
        }

        var payload = $"{listingId:N}|{reservationId:N}|{expUnix}";
        byte[] presented;
        try
        {
            presented = Base64UrlDecode(parts[3]);
        }
        catch (FormatException)
        {
            return Invalid(FailureInvalidFormat);
        }

        var expected = Sign(payload);
        if (!CryptographicOperations.FixedTimeEquals(expected, presented))
            return Invalid(FailureInvalidSignature);

        var expiresAt = DateTimeOffset.FromUnixTimeSeconds(expUnix);
        if (now >= expiresAt)
            return new PickupTokenVerification(false, listingId, reservationId, FailureExpired);

        return new PickupTokenVerification(true, listingId, reservationId, null);
    }

    private byte[] Sign(string payload)
    {
        var key = Encoding.UTF8.GetBytes(_options.Secret);
        return HMACSHA256.HashData(key, Encoding.UTF8.GetBytes(payload));
    }

    private static PickupTokenVerification Invalid(string code) =>
        new(false, null, null, code);

    // RFC 4648 URL-safe base64 without padding. QR payloads keep more mileage without '+' and '/'.
    private static string Base64UrlEncode(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static byte[] Base64UrlDecode(string value)
    {
        var padded = value.Replace('-', '+').Replace('_', '/');
        switch (padded.Length % 4)
        {
            case 2: padded += "=="; break;
            case 3: padded += "="; break;
        }
        return Convert.FromBase64String(padded);
    }
}
