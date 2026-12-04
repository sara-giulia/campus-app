using CampusMarket.Api.Common.CQRS;

namespace CampusMarket.Api.Features.Admin.ModelVersions.GetModelVersions;

// Model is the raw route value ("category", "Spam", ...); the handler parses it.
public sealed record GetModelVersionsQuery(string Model) : IQuery<GetModelVersionsResponse>;
