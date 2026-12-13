using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.ML;
using CampusMarket.Api.Domain.AuditLog;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.ModelVersions;

namespace CampusMarket.Api.Features.Admin.ModelVersions.ActivateModelVersion;

// Makes a version (BuiltIn or Accepted) the one the API predicts with; a rollback is the same on an older version.
// Before anything changes: 404 for an unknown version, 400 for a Rejected one, 409 for the active one, and
// 400 ModelVersion.Unavailable for a BuiltIn version whose file is no longer shipped (nothing saved, no audit).
// 1. In one transaction: the previous active version is deactivated and saved first (unique index on the active
//    version of a model), then this one is activated with its audit entry ("vX -> vY") and saved.
// 2. Only after the commit the model is loaded and swapped in IActiveModels.
// 3. If the model still cannot be loaded (an unexpected failure, such as a corrupt artifact), the previous version
//    is made active again in the database (with an audit entry saying so) and the exception goes on, so the Admin
//    gets a 500 and the API keeps the previous model.
public sealed class ActivateModelVersionHandler(
    IModelVersionRepository versions,
    IAuditLogRepository auditLog,
    IActiveModels activeModels,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
    : ICommandHandler<ActivateModelVersionCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(ActivateModelVersionCommand command, CancellationToken ct)
    {
        var model = MlModels.Parse(command.Model);
        var version = model is null ? null : await versions.GetByIdAsync(command.VersionId, ct);
        if (model is null || version is null || version.Model != model)
            return Result<Guid>.Failure(ModelVersionErrors.NotFound(command.VersionId));

        var error = version.CheckCanActivate();
        if (error is not null)
            return Result<Guid>.Failure(error);
        if (!activeModels.IsAvailable(version))
            return Result<Guid>.Failure(ModelVersionErrors.Unavailable(version.Version));

        var previous = await versions.GetActiveAsync(model.Value, ct);
        var now = timeProvider.GetUtcNow();
        await MoveActiveAsync(previous, version, command.AdminId, now, Describe(previous, version), ct);

        try
        {
            // Not cancelled with the request: once the database says this version is active, the API must
            // either load it or put the previous one back.
            await activeModels.LoadAsync(version, CancellationToken.None);
        }
        catch (Exception)
        {
            if (previous is not null)
                await MoveActiveAsync(version, previous, command.AdminId, timeProvider.GetUtcNow(),
                    $"{Describe(version, previous)} (restored: v{version.Version} could not be loaded)", CancellationToken.None);
            else
                await DeactivateAsync(version);
            throw;
        }

        return version.Id;
    }

    private async Task MoveActiveAsync(
        ModelVersion? from, ModelVersion to, Guid adminId, DateTimeOffset now, string details, CancellationToken ct)
    {
        await unitOfWork.ExecuteInTransactionAsync(async () =>
        {
            if (from is not null)
            {
                from.Deactivate();
                await unitOfWork.CommitAsync(ct);
            }

            var activated = to.Activate(adminId, now);
            if (activated.IsFailure)
                throw new InvalidOperationException(activated.Error.Message);

            auditLog.AddIfValid(AuditEntry.Create(new AuditEntry.NewAuditEntry(
                now, adminId, AuditActorRole.Admin, AuditAction.ModelVersionActivated,
                AuditTargetType.ModelVersion, to.Id.ToString(), details)));
            await unitOfWork.CommitAsync(ct);
        }, ct);
    }

    private async Task DeactivateAsync(ModelVersion version)
    {
        version.Deactivate();
        await unitOfWork.CommitAsync(CancellationToken.None);
    }

    private static string Describe(ModelVersion? from, ModelVersion to) =>
        $"{(from is null ? "none" : $"v{from.Version}")} -> v{to.Version}";
}
