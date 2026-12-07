using CampusMarket.Api.Domain.Members;

namespace CampusMarket.Api.Features.Members;

public static class AvatarUrls
{
    // The full picture (GET); "<url>/thumbnail" is the small one. Null without a picture.
    public static string? For(Member? member) =>
        member?.AvatarId is { } avatarId ? $"/api/v1/members/{member.Id}/avatar/{avatarId}" : null;
}
