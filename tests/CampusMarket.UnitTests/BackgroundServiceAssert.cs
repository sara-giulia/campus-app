using Microsoft.Extensions.Hosting;

namespace CampusMarket.UnitTests;

// Shared by the tests of the background services (in Features/ and Infrastructure/): waits with a time limit,
// so a bug cannot hang the run, and checks how the service task ended.
public static class BackgroundServiceAssert
{
    // Polls until the condition holds or the time runs out.
    public static async Task<bool> WaitUntilAsync(Func<bool> condition, int timeoutMs = 5000)
    {
        var deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
        while (DateTime.UtcNow < deadline)
        {
            if (condition())
                return true;
            await Task.Delay(20);
        }

        return condition();
    }

    // StopAsync is never called, so the stopping token is not cancelled.
    public static async Task EndsCancelledWithoutStopAsync(BackgroundService service)
    {
        (await WaitUntilAsync(() => service.ExecuteTask!.IsCompleted)).Should().BeTrue();
        service.ExecuteTask!.IsCanceled.Should().BeTrue();
        await FluentActions.Awaiting(() => service.ExecuteTask!).Should().ThrowAsync<OperationCanceledException>();
    }

    // StopAsync is never called, so the stopping token is not cancelled.
    public static async Task EndsNormallyWithoutStopAsync(BackgroundService service)
    {
        (await WaitUntilAsync(() => service.ExecuteTask!.IsCompleted)).Should().BeTrue();
        service.ExecuteTask!.IsCompletedSuccessfully.Should().BeTrue();
    }
}
