using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Push;
using CampusMarket.Api.Domain.Common;

namespace CampusMarket.Api.Features.Push.GetPushPublicKey;

public sealed class GetPushPublicKeyHandler(IPushSender sender)
    : IQueryHandler<GetPushPublicKeyQuery, GetPushPublicKeyResponse>
{
    public Task<Result<GetPushPublicKeyResponse>> HandleAsync(GetPushPublicKeyQuery query, CancellationToken ct) =>
        Task.FromResult(sender.PublicKey is { } key
            ? Result<GetPushPublicKeyResponse>.Success(new GetPushPublicKeyResponse(key))
            : Result<GetPushPublicKeyResponse>.Failure(PushErrors.NotConfigured()));
}
