namespace CampusMarket.Api.Features.Payments.PromoteListing;

// The browser redirects to Url; SessionId is only exposed so the frontend can show it on the
// success page if needed (Stripe appends session_id to SuccessUrl on its own).
public sealed record PromoteListingResponse(string SessionId, string Url);
