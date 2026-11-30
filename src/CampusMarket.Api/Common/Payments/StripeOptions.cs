namespace CampusMarket.Api.Common.Payments;

// Bound from the "Stripe" configuration section. The two secrets (SecretKey, WebhookSecret) must
// NEVER live in appsettings.*.json: they come from env vars (Stripe__SecretKey, Stripe__WebhookSecret)
// set on Render. The other values are not secret and may stay in appsettings.json.
public sealed class StripeOptions
{
    public const string SectionName = "Stripe";
    public const int DefaultPromotionDays = 7;
    public const long DefaultPromotionAmountMinor = 1000;
    public const string DefaultCurrency = "ron";

    // Stripe test keys look like "sk_test_..."; the live key is "sk_live_...". A Checkout session
    // cannot be created without it, so the PromoteListing handler refuses the call when it is empty.
    public string SecretKey { get; set; } = string.Empty;

    // Stripe webhook signing secret ("whsec_..."). The webhook endpoint rejects every request whose
    // Stripe-Signature header cannot be verified with this secret.
    public string WebhookSecret { get; set; } = string.Empty;

    // How many days the promotion lasts after a successful payment. Spec: 7 days.
    public int PromotionDays { get; set; } = DefaultPromotionDays;

    // Price of one 7-day promotion, in the minor units of Currency (e.g. 1000 = 10.00 RON).
    public long PromotionAmountMinor { get; set; } = DefaultPromotionAmountMinor;

    // ISO 4217 three-letter code, lower case (as Stripe expects it).
    public string Currency { get; set; } = DefaultCurrency;

    // Where the browser lands after Stripe Checkout; Stripe appends "?session_id={CHECKOUT_SESSION_ID}"
    // to SuccessUrl when it contains the placeholder. Both are read from configuration so Render and
    // local dev can use different frontend URLs.
    public string SuccessUrl { get; set; } = string.Empty;
    public string CancelUrl { get; set; } = string.Empty;
}
