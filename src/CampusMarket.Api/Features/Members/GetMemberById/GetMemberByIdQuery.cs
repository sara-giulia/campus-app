using CampusMarket.Api.Common.CQRS;

namespace CampusMarket.Api.Features.Members.GetMemberById;

// RequesterId and IsAdmin decide whether the email is returned (only to the member themself or an Admin).
public sealed record GetMemberByIdQuery(Guid Id, Guid? RequesterId = null, bool IsAdmin = false)
    : IQuery<GetMemberByIdResponse>;
