using CampusMarket.Api.Common.CQRS;

namespace CampusMarket.Api.Features.Members.UploadMyAvatar;

// The member comes from the token; Content is the file (at most Photo.MaxSizeBytes + 1 bytes are read).
public sealed record UploadMyAvatarCommand(Guid MemberId, byte[] Content) : ICommand<UploadMyAvatarResponse>;
