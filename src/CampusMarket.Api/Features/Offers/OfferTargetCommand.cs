namespace CampusMarket.Api.Features.Offers;

/// <summary>
/// Shared shape for offer actions that target an existing offer by Id and are authorized by the
/// logged-in member: Accept, Reject, Withdraw and Counter all read the same two fields from the request.
/// Make is the exception (it targets a listing, not an existing offer), so it does not extend this base.
/// </summary>
public abstract record OfferTargetCommand(Guid MemberId, Guid OfferId);
