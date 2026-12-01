using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.ModelVersions;
using Microsoft.Extensions.Options;

namespace CampusMarket.Api.Infrastructure.ML.Versions;

// Runs once at startup, before the API accepts requests (StartAsync is awaited by the host), after the
// database migrations. For each versioned model (Category, Spam):
//  - no version yet: the shipped file in ml-models becomes v0, BuiltIn and active;
//  - the shipped file has a SHA-256 no BuiltIn version has (a deploy with a new model): it becomes a new BuiltIn
//    version, activated only when the active version was BuiltIn (a retrained model chosen by an Admin stays);
//  - then the active version is loaded into ActiveModelRegistry.
// A failure is logged and leaves that model unloaded: /health/ready reports it and its predictions fail.
public sealed partial class ModelVersionStartup(
    IServiceScopeFactory scopeFactory,
    ActiveModelRegistry registry,
    IOptions<MlOptions> mlOptions,
    TimeProvider timeProvider,
    ILogger<ModelVersionStartup> logger)
    : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        foreach (var model in Enum.GetValues<MlModel>())
        {
            try
            {
                await StartModelAsync(model, cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                LogFailed(logger, ex, model);
            }
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    private async Task StartModelAsync(MlModel model, CancellationToken ct)
    {
        using var scope = scopeFactory.CreateScope();
        var versions = scope.ServiceProvider.GetRequiredService<IModelVersionRepository>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        await RegisterShippedFileAsync(model, versions, unitOfWork, ct);

        var active = await versions.GetActiveAsync(model, ct);
        if (active is null)
        {
            LogNoActiveVersion(logger, model);
            return;
        }

        await registry.LoadAsync(active, ct);
    }

    private async Task RegisterShippedFileAsync(
        MlModel model, IModelVersionRepository versions, IUnitOfWork unitOfWork, CancellationToken ct)
    {
        var path = ShippedModels.PathOf(mlOptions.Value, model);
        if (!File.Exists(path))
        {
            LogShippedFileMissing(logger, model, ShippedModels.FileName(model));
            return;
        }

        var sha = await ShippedModels.Sha256Async(path, ct);
        var all = await versions.GetByModelAsync(model, ct);
        var known = all.FirstOrDefault(v => v.Status == ModelVersionStatus.BuiltIn && v.ModelSha256 == sha);
        var active = await versions.GetActiveAsync(model, ct);

        if (known is not null)
        {
            // Nothing new was shipped. Only when no version is active at all (should not happen) the shipped one is used.
            if (active is null && await versions.GetByIdAsync(known.Id, ct) is { } tracked)
            {
                tracked.Activate(null, timeProvider.GetUtcNow());
                await unitOfWork.CommitAsync(ct);
            }
            return;
        }

        var number = all.Count == 0 ? 0 : all.Max(v => v.Version) + 1;
        var builtIn = ModelVersion.CreateBuiltIn(model, number, sha, timeProvider.GetUtcNow());
        if (builtIn.IsFailure)
            throw new InvalidOperationException(builtIn.Error.Message);

        var activate = active is null || active.Status == ModelVersionStatus.BuiltIn;
        await unitOfWork.ExecuteInTransactionAsync(async () =>
        {
            if (activate)
            {
                active?.Deactivate();
                // The old active version first (unique index on the active version of a model).
                await unitOfWork.CommitAsync(ct);
                builtIn.Value.Activate(null, timeProvider.GetUtcNow());
            }

            versions.Add(builtIn.Value);
            await unitOfWork.CommitAsync(ct);
        }, ct);

        LogBuiltInRegistered(logger, model, number, activate);
    }

    [LoggerMessage(Level = LogLevel.Information,
        Message = "Registered the shipped {Model} model as BuiltIn v{Version} (activated: {Activated}).")]
    private static partial void LogBuiltInRegistered(ILogger logger, MlModel model, int version, bool activated);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The shipped {Model} model file {FileName} is missing.")]
    private static partial void LogShippedFileMissing(ILogger logger, MlModel model, string fileName);

    [LoggerMessage(Level = LogLevel.Error, Message = "The {Model} model has no active version; its predictions will fail.")]
    private static partial void LogNoActiveVersion(ILogger logger, MlModel model);

    [LoggerMessage(Level = LogLevel.Error, Message = "Could not register or load the active version of the {Model} model.")]
    private static partial void LogFailed(ILogger logger, Exception exception, MlModel model);
}
