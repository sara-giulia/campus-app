namespace CampusMarket.Api.Common.Pickup;

// "PickupToken" section of the configuration. The seller shows a QR with a short-lived signed token;
// the buyer scans it and the server confirms the sale using the same token. The secret keeps the token
// unforgeable — set PickupToken__Secret in the environment (never commit it); dev and the integration
// test factory fall back to a deterministic key.
public sealed class PickupTokenOptions
{
    public const string SectionName = "PickupToken";
    public const int MinSecretLength = 32;

    // The HMAC-SHA256 secret used to sign and verify pickup tokens. At least MinSecretLength characters.
    public string Secret { get; set; } = "dev-pickup-token-secret-at-least-32-chars";

    // How long a freshly signed token is accepted at /pickup/confirm. 15 minutes is long enough for a
    // handoff and short enough that a copied QR is not useful hours later.
    public int LifetimeMinutes { get; set; } = 15;
}
