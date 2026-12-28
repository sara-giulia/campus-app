namespace CampusMarket.Api.Features.Listings.GeneratePickupToken;

// The signed pickup token and its absolute expiration. The frontend embeds the token in the QR and
// starts a countdown off ExpiresAt so the seller can request a fresh one before it runs out.
public sealed record GeneratePickupTokenResponse(string Token, DateTimeOffset ExpiresAt);
