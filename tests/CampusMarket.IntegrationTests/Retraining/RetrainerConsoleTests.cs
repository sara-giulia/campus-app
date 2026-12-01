extern alias retrainer;

using System.Text.Json;
using CampusMarket.Api.Domain.AuditLog;
using CampusMarket.Api.Domain.ModelVersions;
using CampusMarket.Api.Infrastructure.Persistence;
using CampusMarket.IntegrationTests.Infrastructure;
using FluentAssertions;
using retrainer::CampusMarket.ML.Retrainer;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace CampusMarket.IntegrationTests.Retraining;

// The retrainer sets process environment variables (its only configuration) and redirects the console, so it must
// never run in parallel with another test.
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class RetrainerEnvironmentCollection
{
    public const string Name = "Retrainer environment";
}

// ml/CampusMarket.ML.Retrainer, the worker of retrain.yml, run in this process through its entry point (so it is
// measured), against this test's database. Its configuration is the environment, as in the workflow:
// ConnectionStrings__CampusMarket or NEON_DATABASE_URL, plus the small training set and the gate of the other tests.
[Collection(RetrainerEnvironmentCollection.Name)]
public sealed class RetrainerConsoleTests : RetrainingTestBase
{
    private const string DefaultFailReason = "The retraining workflow ended without finishing the run.";
    private const string Usage = "Usage: CampusMarket.ML.Retrainer --run <runId> | --fail <runId> [--reason <text>]";

    private static readonly string[] NoArguments = [];
    private static readonly string[] OnlyRun = ["--run"];
    private static readonly string[] UnknownMode = ["--delete", "6d1f6f0e-1c7a-4c4b-9a52-55a1b5d8d0a1"];
    private static readonly string[] NotAGuid = ["--run", "not-a-guid"];

    private sealed record Outcome(int ExitCode, string Output, string Error);

    // The test database with its password (the DbContext's own connection string no longer has it once opened).
    private Task<string> ConnectionStringAsync() =>
        QueryDbAsync(db => Task.FromResult(SharedPostgres.ConnectionStringFor(db.Database.GetDbConnection().Database)));

    // The settings the workflow would have, as environment variables (':' becomes "__").
    private static Dictionary<string, string?> WorkerEnvironment(string? connectionString, string data = SmallData)
    {
        var environment = new Dictionary<string, string?>
        {
            ["ConnectionStrings__CampusMarket"] = connectionString,
            ["NEON_DATABASE_URL"] = null,
            ["Ml__Retraining__DataPath"] = DataPath(data),
            ["Ml__Retraining__MinNewExamples"] = "2",
            ["Ml__Retraining__MinSpamPerLabel"] = "1",
            ["Ml__Retraining__MinCategoryExamples"] = "2",
            ["Ml__Retraining__FeedbackWeight"] = "5",
            ["Ml__Retraining__FeedbackHoldoutPercent"] = "20"
        };
        foreach (var (key, value) in GateSettings(categoryPasses: true, spamPasses: false))
            environment[key.Replace(":", "__", StringComparison.Ordinal)] = value;
        return environment;
    }

    // Runs the retrainer's entry point with these arguments and environment variables, then puts the environment and
    // the console back as they were.
    private static async Task<Outcome> RetrainerAsync(string[] args, Dictionary<string, string?> environment)
    {
        var saved = environment.Keys.ToDictionary(k => k, Environment.GetEnvironmentVariable);
        var (output, error) = (Console.Out, Console.Error);
        // Not disposed: the console logger of the retrainer's host may still hold them.
        var outWriter = new StringWriter();
        var errorWriter = new StringWriter();
        try
        {
            foreach (var (key, value) in environment)
                Environment.SetEnvironmentVariable(key, value);
            Console.SetOut(outWriter);
            Console.SetError(errorWriter);

            var entry = typeof(DatabaseUrl).Assembly.EntryPoint!;
            // Bounded like the in-process runs, so a stuck retrainer fails the test instead of hanging the whole run.
            var result = await Task.Run(() => entry.Invoke(null, [args])).WaitAsync(RunTimeout);
            var exitCode = result is Task<int> task ? await task : (int)result!;
            return new Outcome(exitCode, outWriter.ToString(), errorWriter.ToString());
        }
        finally
        {
            Console.SetOut(output);
            Console.SetError(error);
            foreach (var (key, value) in saved)
                Environment.SetEnvironmentVariable(key, value);
        }
    }

    // What the retrainer printed, line by line (its host also logs to the console).
    private static string[] OutputLines(Outcome outcome) => outcome.Output.Split(Environment.NewLine);

    private Task<RetrainingRun?> RunOrNullAsync(Guid id) =>
        QueryDbAsync(db => db.RetrainingRuns.AsNoTracking().SingleOrDefaultAsync(r => r.Id == id));

    private static RetrainingRun Queued() => RetrainingRun.Queue(AdminId, DateTimeOffset.UtcNow).Value;

    private static RetrainingRun Running()
    {
        var run = Queued();
        run.Start(DateTimeOffset.UtcNow, GetRetrainingRunsTests.CountsJson());
        return run;
    }

    // The fields of a version that depend only on the data and the code, not on the database it was saved in.
    private static object Comparable(ModelVersion v)
    {
        using var metrics = JsonDocument.Parse(v.Metrics!);
        return new
        {
            v.Model, v.Version, v.Status, v.IsActive, v.Algorithm, v.Settings, v.TrainRowCount, v.FeedbackRowCount,
            v.DatasetSha256, Reasons = v.GateReasonList(),
            Candidate = metrics.RootElement.GetProperty("candidate").GetRawText(),
            Current = metrics.RootElement.GetProperty("current").GetProperty("evaluation").GetRawText(),
            Feedback = metrics.RootElement.GetProperty("feedback").GetRawText()
        };
    }

    [Fact]
    public async Task Given_AQueuedRun_When_TheRetrainerRunsIt_Then_ItSavesTheSameVersionsAndStateAsTheInProcessWorker()
    {
        // Arrange: the same feedback in this database (for the retrainer) and in a second one (for the in-process worker).
        var feedback = new List<object>([.. CategoryFeedback(CreatedAt), .. SpamFeedback(CreatedAt)]);
        await SeedAsync([.. feedback]);
        var queued = Queued();
        await SeedAsync(queued);

        await using var inProcessFactory = new CampusMarketApiFactory();
        await using (var scope = inProcessFactory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CampusMarketDbContext>();
            db.AddRange(feedback);
            await db.SaveChangesAsync();
        }

        await using var inProcess = inProcessFactory.WithWebHostBuilder(builder => UseRetraining(builder, SmallData));
        using var inProcessClient = AdminClient(inProcess);
        var expectedRun = await WaitForRunAsync(inProcessClient, await StartRunAsync(inProcessClient));
        List<ModelVersion> expectedVersions;
        await using (var scope = inProcessFactory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CampusMarketDbContext>();
            expectedVersions = await db.ModelVersions.AsNoTracking().Where(v => v.RunId == expectedRun.Id).OrderBy(v => v.Model).ToListAsync();
        }

        // Act
        var outcome = await RetrainerAsync(["--run", queued.Id.ToString()], WorkerEnvironment(await ConnectionStringAsync()));

        // Assert
        outcome.ExitCode.Should().Be(0, outcome.Output + outcome.Error);
        OutputLines(outcome).Should().Contain($"Run {queued.Id}: Succeeded.");
        var run = await RunOrNullAsync(queued.Id);
        run!.Status.Should().Be(RetrainingRunStatus.Succeeded);
        run.Stage.Should().Be(expectedRun.Stage);
        run.Progress.Should().Be(expectedRun.Progress);
        run.Error.Should().BeNull();
        RetrainingExampleCounts.FromJson(run.ExampleCounts).Should().BeEquivalentTo(
            RetrainingExampleCounts.FromJson(expectedRun.ExampleCounts!.Value.GetRawText()));

        var versions = await QueryDbAsync(db => db.ModelVersions.AsNoTracking().Where(v => v.RunId == queued.Id).OrderBy(v => v.Model).ToListAsync());
        versions.Select(Comparable).Should().BeEquivalentTo(expectedVersions.Select(Comparable), options => options.WithStrictOrdering());
        versions.Select(v => v.Status).Should().Equal(ModelVersionStatus.Accepted, ModelVersionStatus.Rejected);
        (await QueryDbAsync(db => db.ModelArtifacts.CountAsync())).Should().Be(1);
        (await QueryDbAsync(db => db.Set<AuditEntry>().Select(e => e.Action).ToListAsync()))
            .Should().BeEquivalentTo([AuditAction.ModelVersionAccepted, AuditAction.ModelVersionRejected]);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Given_AQueuedRun_When_TheRetrainerFailsItWithoutAReason_Then_ItIsFailedWithTheDefaultReason(bool reasonFlagWithoutText)
    {
        // Arrange
        var queued = Queued();
        await SeedAsync(queued);
        string[] args = reasonFlagWithoutText ? ["--fail", queued.Id.ToString(), "--reason"] : ["--fail", queued.Id.ToString()];

        // Act
        var outcome = await RetrainerAsync(args, WorkerEnvironment(await ConnectionStringAsync()));

        // Assert
        outcome.ExitCode.Should().Be(0);
        OutputLines(outcome).Should().Contain($"Run {queued.Id} marked Failed.");
        var run = await RunOrNullAsync(queued.Id);
        run!.Status.Should().Be(RetrainingRunStatus.Failed);
        run.Error.Should().Be(DefaultFailReason);
        run.StartedAt.Should().BeNull();
        run.FinishedAt.Should().NotBeNull();
    }

    [Fact]
    public async Task Given_ARunningRun_When_TheRetrainerFailsItWithAReason_Then_ItIsFailedWithThatReason()
    {
        // Arrange
        var running = Running();
        await SeedAsync(running);

        // Act
        var outcome = await RetrainerAsync(
            ["--fail", running.Id.ToString(), "--reason", "The job was cancelled."], WorkerEnvironment(await ConnectionStringAsync()));

        // Assert
        outcome.ExitCode.Should().Be(0);
        OutputLines(outcome).Should().Contain($"Run {running.Id} marked Failed.");
        var run = await RunOrNullAsync(running.Id);
        run!.Status.Should().Be(RetrainingRunStatus.Failed);
        run.Error.Should().Be("The job was cancelled.");
        run.StartedAt.Should().NotBeNull();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Given_ARunThatIsNotOpen_When_TheRetrainerFailsIt_Then_NothingChanges(bool exists)
    {
        // Arrange
        var finished = Queued();
        finished.FailBeforeStart("The retraining queue is full.", DateTimeOffset.UtcNow);
        await SeedAsync(finished);
        var id = exists ? finished.Id : Guid.NewGuid();

        // Act
        var outcome = await RetrainerAsync(["--fail", id.ToString()], WorkerEnvironment(await ConnectionStringAsync()));

        // Assert
        outcome.ExitCode.Should().Be(0);
        OutputLines(outcome).Should().Contain($"Run {id} was not open; nothing to do.");
        (await RunOrNullAsync(finished.Id))!.Error.Should().Be("The retraining queue is full.");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Given_ARunThatIsNotQueued_When_TheRetrainerRunsIt_Then_ItExitsWith3AndChangesNothing(bool exists)
    {
        // Arrange
        var running = Running();
        await SeedAsync(running);
        var id = exists ? running.Id : Guid.NewGuid();

        // Act
        var outcome = await RetrainerAsync(["--run", id.ToString()], WorkerEnvironment(await ConnectionStringAsync()));

        // Assert
        outcome.ExitCode.Should().Be(3);
        OutputLines(outcome).Should().Contain($"Run {id}: not queued, nothing done.");
        (await RunOrNullAsync(running.Id))!.Status.Should().Be(RetrainingRunStatus.Running);
        (await QueryDbAsync(db => db.ModelVersions.CountAsync())).Should().Be(2);
    }

    [Fact]
    public async Task Given_AQueuedRunOlderThanTheLimit_When_TheRetrainerRunsIt_Then_ItIsFailedAndTheExitCodeIs1()
    {
        // Arrange
        var stale = RetrainingRun.Queue(AdminId, DateTimeOffset.UtcNow.AddMinutes(-16)).Value;
        await SeedAsync(stale);

        // Act
        var outcome = await RetrainerAsync(["--run", stale.Id.ToString()], WorkerEnvironment(await ConnectionStringAsync()));

        // Assert
        outcome.ExitCode.Should().Be(1);
        OutputLines(outcome).Should().Contain($"Run {stale.Id}: Failed.");
        var run = await RunOrNullAsync(stale.Id);
        run!.Status.Should().Be(RetrainingRunStatus.Failed);
        run.Error.Should().Be(RetrainingRun.QueuedTooLongMessage(TimeSpan.FromMinutes(15)));
    }

    [Fact]
    public async Task Given_NoFeedbackAnyMore_When_TheRetrainerRunsTheRun_Then_ItIsFailedWithWhatIsMissing()
    {
        // Arrange
        var queued = Queued();
        await SeedAsync(queued);

        // Act
        var outcome = await RetrainerAsync(["--run", queued.Id.ToString()], WorkerEnvironment(await ConnectionStringAsync()));

        // Assert
        outcome.ExitCode.Should().Be(1);
        var run = await RunOrNullAsync(queued.Id);
        run!.Status.Should().Be(RetrainingRunStatus.Failed);
        run.Error.Should().Be("No model can be retrained any more: "
            + "Category: 0 new examples since the last retraining, at least 2 needed. Category: 0 examples, at least 2 needed. "
            + "Spam: 0 new examples since the last retraining, at least 2 needed. Spam: 0 'spam' examples, at least 1 needed. "
            + "Spam: 0 'not spam' examples, at least 1 needed.");
        RetrainingExampleCounts.FromJson(run.ExampleCounts)!.TrainedModels.Should().BeEmpty();
        (await QueryDbAsync(db => db.ModelVersions.CountAsync())).Should().Be(2);
    }

    [Fact]
    public async Task Given_TheTrainingDataIsMissing_When_TheRetrainerRunsTheRun_Then_ItIsFailedWithTheFolder()
    {
        // Arrange
        await SeedFeedbackAsync(CategoryFeedback(CreatedAt));
        var queued = Queued();
        await SeedAsync(queued);
        var environment = WorkerEnvironment(await ConnectionStringAsync());
        var noData = DataPath("NoSuchFolder");
        environment["Ml__Retraining__DataPath"] = noData;

        // Act
        var outcome = await RetrainerAsync(["--run", queued.Id.ToString()], environment);

        // Assert
        outcome.ExitCode.Should().Be(1);
        var run = await RunOrNullAsync(queued.Id);
        run!.Status.Should().Be(RetrainingRunStatus.Failed);
        run.Error.Should().Be($"The training data (listings.csv and external.csv) was not found in '{noData}'.");
        run.StartedAt.Should().BeNull();
        (await QueryDbAsync(db => db.ModelVersions.CountAsync())).Should().Be(2);
    }

    [Fact]
    public async Task Given_NeonDatabaseUrl_When_TheRetrainerFailsARun_Then_TheUrlIsConvertedAndUsed()
    {
        // Arrange
        var queued = Queued();
        await SeedAsync(queued);
        var builder = new NpgsqlConnectionStringBuilder(await ConnectionStringAsync());
        var environment = WorkerEnvironment(connectionString: null);
        environment["NEON_DATABASE_URL"] =
            $"postgresql://{Uri.EscapeDataString(builder.Username!)}:{Uri.EscapeDataString(builder.Password!)}@{builder.Host}:{builder.Port}/{builder.Database}?sslmode=disable";

        // Act
        var outcome = await RetrainerAsync(["--fail", queued.Id.ToString()], environment);

        // Assert
        outcome.ExitCode.Should().Be(0, outcome.Error);
        OutputLines(outcome).Should().Contain($"Run {queued.Id} marked Failed.");
        (await RunOrNullAsync(queued.Id))!.Status.Should().Be(RetrainingRunStatus.Failed);
        (outcome.Output + outcome.Error).Should().NotContain(builder.Password);
    }

    [Fact]
    public async Task Given_NoDatabase_When_TheRetrainerStarts_Then_ItExitsWith2()
    {
        // Arrange
        var queued = Queued();
        await SeedAsync(queued);

        // Act
        var outcome = await RetrainerAsync(["--run", queued.Id.ToString()], WorkerEnvironment(connectionString: null));

        // Assert
        outcome.ExitCode.Should().Be(2);
        outcome.Error.Should().Be($"No database: set ConnectionStrings__CampusMarket or NEON_DATABASE_URL.{Environment.NewLine}");
        outcome.Output.Should().BeEmpty();
        (await RunOrNullAsync(queued.Id))!.Status.Should().Be(RetrainingRunStatus.Queued);
    }

    public static TheoryData<string[]> WrongArguments => new()
    {
        NoArguments,
        OnlyRun,
        UnknownMode,
        NotAGuid
    };

    [Theory]
    [MemberData(nameof(WrongArguments))]
    public async Task Given_WrongArguments_When_TheRetrainerStarts_Then_ItPrintsTheUsageAndExitsWith2(string[] args)
    {
        // Arrange
        var queued = Queued();
        await SeedAsync(queued);

        // Act
        var outcome = await RetrainerAsync(args, WorkerEnvironment(await ConnectionStringAsync()));

        // Assert
        outcome.ExitCode.Should().Be(2);
        outcome.Error.Should().Be(Usage + Environment.NewLine);
        (await RunOrNullAsync(queued.Id))!.Status.Should().Be(RetrainingRunStatus.Queued);
    }
}
