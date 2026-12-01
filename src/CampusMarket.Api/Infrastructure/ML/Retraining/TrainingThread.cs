namespace CampusMarket.Api.Infrastructure.ML.Retraining;

// Runs the CPU work of a retraining (ML.NET training and measuring, seconds to minutes) on its own background
// thread with a low priority, instead of a thread-pool thread the API needs for requests.
public static class TrainingThread
{
    public const string Name = "ml-retraining";

    public static Task<T> RunAsync<T>(Func<T> work)
    {
        var done = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try
            {
                done.SetResult(work());
            }
            catch (Exception ex)
            {
                done.SetException(ex);
            }
        })
        {
            IsBackground = true,
            Name = Name,
            Priority = ThreadPriority.BelowNormal
        };
        thread.Start();
        return done.Task;
    }
}
