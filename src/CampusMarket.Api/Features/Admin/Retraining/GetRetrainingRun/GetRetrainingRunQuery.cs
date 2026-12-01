using CampusMarket.Api.Common.CQRS;

namespace CampusMarket.Api.Features.Admin.Retraining.GetRetrainingRun;

// Admins only (the endpoint needs the "Admin" policy).
public sealed record GetRetrainingRunQuery(Guid RunId) : IQuery<RetrainingRunItem>;
