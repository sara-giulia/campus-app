using CampusMarket.Api.Domain.Common;

namespace CampusMarket.Api.Features.Admin.Retraining;

internal static class RetrainingErrors
{
    public static Error AlreadyRunning(Guid? runId) =>
        Error.Conflict("Retraining.AlreadyRunning", runId is { } id
            ? $"Retraining run '{id}' is still queued or running; wait for it to finish."
            : "Another retraining run was started at the same moment; wait for it to finish.");

    public static Error NotEnoughExamples(IReadOnlyList<string> problems) =>
        Error.Validation("Retraining.NotEnoughExamples",
            "No model has enough feedback to be retrained. " + string.Join(" ", problems));

    public static Error RunNotFound(Guid runId) =>
        Error.NotFound("Retraining.RunNotFound", $"Retraining run '{runId}' was not found.");

    public static Error InvalidPage() =>
        Error.Validation("Retraining.InvalidPage", "Page must be at least 1.");

    public static Error InvalidPageSize(int max) =>
        Error.Validation("Retraining.InvalidPageSize", $"Page size must be between 1 and {max}.");
}
