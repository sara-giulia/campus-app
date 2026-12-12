using System.Text.Json.Serialization;

namespace CampusMarket.Api.Features.Auth.Refresh;

// RefreshToken is not in the JSON: the endpoint puts it in the HttpOnly cookie (RefreshTokenCookie).
public sealed record RefreshResponse(
    string Token,
    DateTimeOffset ExpiresAt,
    [property: JsonIgnore] string RefreshToken);