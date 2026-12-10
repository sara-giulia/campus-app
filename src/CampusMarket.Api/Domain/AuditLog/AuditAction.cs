namespace CampusMarket.Api.Domain.AuditLog;

// What happened. Stored by name (string), so new values can be added anywhere without breaking old rows;
// an existing name must never be renamed.
public enum AuditAction
{
    // Moderation
    ListingHidden,
    ListingReportsDismissed,
    MemberReportsDismissed,
    MemberSuspended,
    MemberSuspensionLifted,

    // Catalogue administration
    CategoryUpdated,
    PickupPointCreated,
    PickupPointUpdated,

    // Security
    MemberDeleted,
    PasswordChanged,
    PasswordReset,
    TwoFactorEnabled,
    TwoFactorDisabled,
    GoogleAccountCreated,
    AccountLocked,

    // Payments (Stripe promotion)
    PromotionCheckoutStarted,
    PaymentSucceeded,
    PaymentFailed,
    PaymentSucceededPromotionNotApplied,

    // ML models (versions of the Category and Spam models)
    ModelVersionActivated,
    ModelRetrainingStarted,
    ModelVersionAccepted,
    ModelVersionRejected
}
