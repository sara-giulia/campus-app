using CampusMarket.Api.Domain.Members;

namespace CampusMarket.Api.Features.Members.GetMyProfile;

// The password hash is never part of the response.
// TwoFactorEnabled is the member's own flag (false for a Student who has not opted in).
// TwoFactorRequired is "the sign-in actually asks for the code": always true for Admin.
public sealed record GetMyProfileResponse(
    Guid Id,
    string Name,
    string Email,
    string Role,
    DateTimeOffset CreatedAt,
    bool TwoFactorEnabled,
    bool TwoFactorRequired,
    string? AvatarUrl)
{
    public static GetMyProfileResponse From(Member member) => new(
        member.Id,
        member.Name,
        member.Email.Value,
        member.Role.ToString(),
        member.CreatedAt,
        member.TwoFactorEnabled,
        member.TwoFactorRequired,
        AvatarUrls.For(member));
}
