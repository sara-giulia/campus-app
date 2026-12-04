using CampusMarket.Api.Common.CQRS;

namespace CampusMarket.Api.Features.Admin.Retraining.StartRetraining;

// Only Admins reach this command (the endpoint needs the "Admin" policy). AdminId comes from the token.
// The result is the id of the new run (Queued).
public sealed record StartRetrainingCommand(Guid AdminId) : ICommand<Guid>;

public sealed record StartRetrainingResponse(Guid RunId);
