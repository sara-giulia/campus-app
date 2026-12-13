using CampusMarket.Api.Domain.Members;

namespace CampusMarket.Api.Features.Members.GetMyProfile;

// The password hash is never part of the response.
// TwoFactorEnabled is the member's own flag (false for a Student who has not opted in).
// TwoFactorRequired is "the sign-in actually asks for the code": always true for Admin.
// WeeklyDigestEnabled is the opt-in for the weekly digest email (PUT /members/me/weekly-digest).
// These field names are the JSON contract the frontend reads (twoFactorEnabled, ...), so they keep their
// names even though the Member properties are IsTwoFactorEnabled / IsTwoFactorRequired / IsWeeklyDigestEnabled.
public sealed record GetMyProfileResponse(
    Guid Id,
    string Name,
    string Email,
    string Role,
    DateTimeOffset CreatedAt,
    bool TwoFactorEnabled,
    bool TwoFactorRequired,
    string? AvatarUrl,
    bool WeeklyDigestEnabled = false)
{
    public static GetMyProfileResponse From(Member member) => new(
        member.Id,
        member.Name,
        member.Email.Value,
        member.Role.ToString(),
        member.CreatedAt,
        member.IsTwoFactorEnabled,
        member.IsTwoFactorRequired,
        AvatarUrls.For(member),
        member.IsWeeklyDigestEnabled);
}
