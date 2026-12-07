using CampusMarket.Api.Common.CQRS;

namespace CampusMarket.Api.Features.Members.DeleteMyAvatar;

public sealed record DeleteMyAvatarCommand(Guid MemberId) : ICommand<Guid>;
