namespace CampusMarket.Api.Domain.AuditLog;

// The authority under which the action was done, not the account's role:
// - Admin: the action needed the Admin rights (an "Admin" policy endpoint, or the IsAdmin branch on
//   someone else's resource);
// - Member: a member acted on their own account, listing or payment (an Admin changing their own
//   password is a Member action);
// - System: no signed-in actor (the Stripe webhook); ActorId is then null.
// Stored by name (string).
public enum AuditActorRole
{
    Member,
    Admin,
    System
}
