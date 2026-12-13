using CampusMarket.Api.Domain.Common;

namespace CampusMarket.Api.Infrastructure.ML.Retraining;

internal static class RetrainingExecutorErrors
{
    public static Error Disabled(string why) => Error.Unavailable("Retraining.Disabled", why);

    public static Error DispatchFailed(string why) => Error.Unavailable("Retraining.DispatchFailed", why);
}
