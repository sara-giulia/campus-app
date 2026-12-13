using System.Security.Claims;

namespace CampusMarket.Api.Common.Auth;

// The authenticated caller: the Id of the member in the token, and whether that member is an admin.
// Only call AsCurrentMember on endpoints that already carry [RequireAuthorization]; it throws on an
// anonymous ClaimsPrincipal (no "sub" claim), the same way GetMemberId does.
public sealed record CurrentMember(Guid MemberId, bool IsAdmin);

public static class CurrentUserExtensions
{
    // Reads the member's Id from the "sub" claim. Only call it on endpoints that need login.
    public static Guid GetMemberId(this ClaimsPrincipal user) =>
        Guid.Parse(user.FindFirst("sub")!.Value);

    // For public endpoints that show more to a logged-in member: null when there is no valid token.
    public static Guid? GetMemberIdOrNull(this ClaimsPrincipal user) =>
        Guid.TryParse(user.FindFirst("sub")?.Value, out var id) ? id : null;

    public static bool IsAdmin(this ClaimsPrincipal user) =>
        user.HasClaim("role", "Admin");

    // One call that gives write endpoints both pieces a command usually needs (MemberId + IsAdmin),
    // instead of calling GetMemberId() and IsAdmin() side by side on every handler.
    public static CurrentMember AsCurrentMember(this ClaimsPrincipal user) =>
        new(user.GetMemberId(), user.IsAdmin());
}