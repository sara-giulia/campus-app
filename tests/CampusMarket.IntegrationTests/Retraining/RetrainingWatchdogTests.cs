using CampusMarket.Api.Domain.ModelVersions;
using CampusMarket.Api.Infrastructure.ML.Retraining;
using CampusMarket.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace CampusMarket.IntegrationTests.Retraining;

// RetrainingRunWatchdog (once at start, then every minute of the TimeProvider) and the start of
// InProcessRetrainingService. The copies replace TimeProvider with a ManualTimeProvider, so "16 minutes later"
// happens with Advance and the watchdog's timer fires at once.
public sealed class RetrainingWatchdogTests : RetrainingTestBase
{
    private const string ServiceCategory = "CampusMarket.Api.Infrastructure.ML.Retraining.InProcessRetrainingService";

    private WebApplicationFactory<Program> ApiWith(
        ManualTimeProvider? clock, bool gitHub, CapturingLoggerProvider? logs = null, Action<IServiceCollection>? services = null) =>
        RetrainingApi(builder =>
        {
            if (gitHub)
                UseGitHub(builder);
            builder.ConfigureTestServices(s =>
            {
                if (clock is not null)
                {
                    s.RemoveAll<TimeProvider>();
                    s.AddSingleton<TimeProvider>(clock);
                }

                if (gitHub)
                    UseFakeGitHub(s, new FakeGitHubHandler());
                services?.Invoke(s);
            });
        }, logs);

    private static void UseFaults(IServiceCollection services, RetrainingRunFaults faults)
    {
        services.AddSingleton(faults);
        services.RemoveAll<IRetrainingRunRepository>();
        services.AddScoped<IRetrainingRunRepository, FaultyRetrainingRunRepository>();
    }

    private Task<RetrainingRun> RunAsync(Guid id) =>
        QueryDbAsync(db => db.RetrainingRuns.AsNoTracking().SingleAsync(r => r.Id == id));

    [Fact]
    public async Task Given_AQueuedRunOlderThanTheLimit_When_TheWatchdogTicks_Then_TheRunIsFailed()
    {
        // Arrange
        await SeedFeedbackAsync([.. CategoryFeedback(CreatedAt), .. SpamFeedback(CreatedAt)]);
        var clock = new ManualTimeProvider();
        await using var api = ApiWith(clock, gitHub: true);
        using var client = AdminClient(api);
        var runId = await StartRunAsync(client);

        // Act
        clock.Advance(TimeSpan.FromMinutes(16));

        // Assert
        var run = await WaitForRunInDbAsync(runId, r => r.Status != RetrainingRunStatus.Queued);
        run.Status.Should().Be(RetrainingRunStatus.Failed);
        run.Error.Should().Be(RetrainingRun.QueuedTooLongMessage(TimeSpan.FromMinutes(15)));
        run.StartedAt.Should().BeNull();
        run.FinishedAt.Should().Be(clock.GetUtcNow().ToMicroseconds());
    }

    [Fact]
    public async Task Given_ARunningRunOfTheWorkflowOlderThanTheLimit_When_TheWatchdogTicks_Then_TheRunIsFailed()
    {
        // Arrange
        var clock = new ManualTimeProvider();
        await using var api = ApiWith(clock, gitHub: true);
        api.CreateClient().Dispose();
        var running = RetrainingRun.Queue(AdminId, clock.GetUtcNow()).Value;
        running.Start(clock.GetUtcNow(), GetRetrainingRunsTests.CountsJson());
        await SeedAsync(running);

        // Act
        clock.Advance(TimeSpan.FromMinutes(91));

        // Assert
        var run = await WaitForRunInDbAsync(running.Id, r => r.Status != RetrainingRunStatus.Running);
        run.Status.Should().Be(RetrainingRunStatus.Failed);
        run.Error.Should().Be(RetrainingRun.RunningTooLongMessage(TimeSpan.FromMinutes(90)));
        run.FinishedAt.Should().Be(clock.GetUtcNow().ToMicroseconds());
    }

    [Fact]
    public async Task Given_AnInProcessRunTraining_When_TheWatchdogTicksAfterTheRunningLimit_Then_TheRunIsNotFailed()
    {
        // Arrange
        await SeedFeedbackAsync([.. CategoryFeedback(CreatedAt), .. SpamFeedback(CreatedAt)]);
        var clock = new ManualTimeProvider();
        var probe = new RetrainingProbe();
        var faults = new RetrainingRunFaults();
        await using var api = ApiWith(clock, gitHub: false, services: s =>
        {
            s.AddSingleton(probe);
            s.RemoveAll<IModelVersionRepository>();
            s.AddScoped<IModelVersionRepository, BlockingModelVersionRepository>();
            UseFaults(s, faults);
        });
        using var client = AdminClient(api);
        probe.Block();
        var runId = await StartRunAsync(client);
        await probe.Reached.WaitAsync(TimeSpan.FromSeconds(30));
        var checksBefore = faults.GetOpenCalls;

        // Act
        clock.Advance(TimeSpan.FromMinutes(91));

        // Assert: the watchdog looked (one more GetOpenAsync), and left the in-process run alone.
        await WaitUntilAsync(() => faults.GetOpenCalls > checksBefore);
        var run = await RunAsync(runId);
        run.Status.Should().Be(RetrainingRunStatus.Running);
        run.FinishedAt.Should().BeNull();
    }

    [Theory]
    [InlineData(RetrainingRunStatus.Queued)]
    [InlineData(RetrainingRunStatus.Running)]
    public async Task Given_AnOpenRun_When_AnInProcessApiStarts_Then_TheRunIsInterrupted(RetrainingRunStatus status)
    {
        // Arrange
        var open = RetrainingRun.Queue(AdminId, DateTimeOffset.UtcNow).Value;
        if (status == RetrainingRunStatus.Running)
            open.Start(DateTimeOffset.UtcNow, GetRetrainingRunsTests.CountsJson());
        await SeedAsync(open);
        var logs = new CapturingLoggerProvider();
        await using var api = ApiWith(clock: null, gitHub: false, logs);
        var before = DateTimeOffset.UtcNow;

        // Act
        api.CreateClient().Dispose();

        // Assert
        var run = await RunAsync(open.Id);
        run.Status.Should().Be(RetrainingRunStatus.Interrupted);
        run.Error.Should().Be(InProcessRetrainingService.RestartedMessage);
        run.FinishedAt.Should().BeOnOrAfter(before.ToMicroseconds()).And.BeOnOrBefore(DateTimeOffset.UtcNow);
        logs.Entries.Should().Contain(e => e.Category == RunnerCategory && e.Level == LogLevel.Warning
            && e.Message == $"Retraining run {open.Id} was interrupted: {InProcessRetrainingService.RestartedMessage}");
    }

    [Fact]
    public async Task Given_TheDatabaseFailsAtStart_When_AnInProcessApiStarts_Then_TheErrorIsLoggedAndTheApiStillStarts()
    {
        // Arrange
        var open = RetrainingRun.Queue(AdminId, DateTimeOffset.UtcNow).Value;
        await SeedAsync(open);
        var logs = new CapturingLoggerProvider();
        var faults = new RetrainingRunFaults { FailGetOpen = true };
        await using var api = ApiWith(clock: null, gitHub: false, logs, s => UseFaults(s, faults));

        // Act
        using var client = api.CreateClient();

        // Assert
        (await client.GetAsync("/health")).StatusCode.Should().Be(System.Net.HttpStatusCode.OK);
        var entry = logs.Entries.Should().ContainSingle(e => e.Category == ServiceCategory && e.Level == LogLevel.Error).Subject;
        entry.Message.Should().Be("Could not mark the open retraining run as interrupted at startup.");
        entry.Exception.Should().BeOfType<InvalidOperationException>().Which.Message.Should().Be(RetrainingRunFaults.UnreachableMessage);
        (await RunAsync(open.Id)).Status.Should().Be(RetrainingRunStatus.Queued);
    }

    [Fact]
    public async Task Given_TheRunCannotBeRead_When_TheInProcessServiceRunsIt_Then_TheFailureIsLoggedAndTheServiceGoesOn()
    {
        // Arrange
        await SeedFeedbackAsync([.. CategoryFeedback(CreatedAt), .. SpamFeedback(CreatedAt)]);
        var logs = new CapturingLoggerProvider();
        var faults = new RetrainingRunFaults();
        await using var api = ApiWith(clock: null, gitHub: false, logs, s => UseFaults(s, faults));
        using var client = AdminClient(api);
        faults.FailGetById = true;

        // Act
        var runId = await StartRunAsync(client);

        // Assert
        var message = $"Retraining run {runId} could not be recorded.";
        await WaitUntilAsync(() => logs.Entries.Any(e => e.Category == ServiceCategory && e.Message == message));
        logs.Entries.Should().Contain(e => e.Category == RunnerCategory && e.Level == LogLevel.Error
                                           && e.Message == $"Retraining run {runId} failed.");
        logs.Entries.Single(e => e.Message == message).Exception!.Message.Should().Be(RetrainingRunFaults.UnreachableMessage);
        (await RunAsync(runId)).Status.Should().Be(RetrainingRunStatus.Queued);
    }

    // Checks the condition every 50 ms for at most 10 s.
    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        var until = DateTimeOffset.UtcNow.AddSeconds(10);
        while (!condition())
        {
            if (DateTimeOffset.UtcNow > until)
                throw new TimeoutException("The expected state was not reached within 10 s.");
            await Task.Delay(50);
        }
    }
}
