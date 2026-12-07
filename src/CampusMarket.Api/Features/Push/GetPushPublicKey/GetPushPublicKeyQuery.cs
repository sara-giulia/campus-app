using CampusMarket.Api.Common.CQRS;

namespace CampusMarket.Api.Features.Push.GetPushPublicKey;

public sealed record GetPushPublicKeyQuery : IQuery<GetPushPublicKeyResponse>;
