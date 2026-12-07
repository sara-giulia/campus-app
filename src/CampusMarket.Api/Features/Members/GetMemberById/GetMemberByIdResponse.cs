using System.Text.Json.Serialization;
using CampusMarket.Api.Domain.Members;

namespace CampusMarket.Api.Features.Members.GetMemberById;

// Email is null, and left out of the JSON, unless the caller is the member themself or an Admin.
public sealed record GetMemberByIdResponse(
    Guid Id,
    string Name,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Email,
    DateTimeOffset CreatedAt,
    string? AvatarUrl)
{
    public static GetMemberByIdResponse From(Member member, bool includeEmail) => new(
        member.Id,
        member.Name,
        includeEmail ? member.Email.Value : null,
        member.CreatedAt,
        AvatarUrls.For(member));
}
