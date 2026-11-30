using CampusMarket.Api.Common.CQRS;

namespace CampusMarket.Api.Features.Admin.ModelVersions.ActivateModelVersion;

// Only Admins reach this command (the endpoint needs the "Admin" policy). AdminId comes from the token.
// Model is the raw route value; a rollback is the same command on an older version.
public sealed record ActivateModelVersionCommand(string Model, Guid VersionId, Guid AdminId) : ICommand<Guid>;
