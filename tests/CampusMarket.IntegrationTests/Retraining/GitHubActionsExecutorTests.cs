using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CampusMarket.Api.Common.ML;
using CampusMarket.Api.Domain.AuditLog;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.ModelVersions;
using CampusMarket.Api.Features.Admin.Retraining.StartRetraining;
using CampusMarket.Api.Infrastructure.ML.Retraining;
using CampusMarket.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace CampusMarket.IntegrationTests.Retraining;

// Ml:Retraining:Executor = GitHubActions: the run is saved Queued and the retrain.yml workflow is dispatched through
// the GitHub REST API. The HttpClient of the executor gets a FakeGitHubHandler; nothing reaches the network.
public sealed class GitHubActionsExecutorTests : RetrainingTestBase
{

    private const string ExecutorCategory = "CampusMarket.Api.Infrastructure.ML.Retraining.GitHubActionsRetrainingExecutor";

    private Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> GitHubApi(
        FakeGitHubHandler gitHub, CapturingLoggerProvider logs, Action<IWebHostBuilder>? configure = null) =>
        RetrainingApi(builder =>
        {
            UseGitHub(builder);
            configure?.Invoke(builder);
            builder.ConfigureTestServices(services => UseFakeGitHub(services, gitHub));
        }, logs);

    private Task<List<RetrainingRun>> RunsAsync() =>
        QueryDbAsync(db => db.RetrainingRuns.AsNoTracking().ToListAsync());

    private static void TokenIsNeverLogged(CapturingLoggerProvider logs) =>
        logs.Entries.Should().NotContain(e => e.Message.Contains(GitHubToken, StringComparison.Ordinal)
                                              || (e.Exception != null && e.Exception.ToString().Contains(GitHubToken, StringComparison.Ordinal)));

    [Fact]
    public async Task Given_GitHubActionsExecutor_When_StartingRetraining_Then_TheWorkflowIsDispatchedWithTheRunId()
    {
        // Arrange
        await SeedFeedbackAsync([.. CategoryFeedback(CreatedAt), .. SpamFeedback(CreatedAt)]);
        var gitHub = new FakeGitHubHandler();
        var logs = new CapturingLoggerProvider();
        await using var api = GitHubApi(gitHub, logs);
        using var client = AdminClient(api);

        // Act
        var response = await client.PostAsync(StartUrl, null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Accepted);
        var runId = (await response.Content.ReadFromJsonAsync<StartRetrainingResponse>(Json))!.RunId;

        var request = gitHub.Requests.Should().ContainSingle().Subject;
        request.Method.Should().Be(HttpMethod.Post);
        request.Uri.AbsoluteUri.Should().Be("http://github.test/api/repos/sara-test/campus%20app/actions/workflows/retrain.yml/dispatches");
        request.Headers["Authorization"].Should().Be($"Bearer {GitHubToken}");
        request.Headers["Accept"].Should().Be("application/vnd.github+json");
        request.Headers["X-GitHub-Api-Version"].Should().Be("2022-11-28");
        request.Headers["User-Agent"].Should().Be("CampusMarket-Retraining/1.0");
        using (var body = JsonDocument.Parse(request.Body!))
        {
            body.RootElement.GetProperty("ref").GetString().Should().Be("main");
            var inputs = body.RootElement.GetProperty("inputs");
            inputs.EnumerateObject().Select(p => p.Name).Should().Equal(GitHubActionsRetrainingExecutor.RunIdInput);
            inputs.GetProperty("run_id").GetString().Should().Be(runId.ToString());
        }

        // Nothing is trained in the API: the run waits for the workflow.
        var run = (await RunsAsync()).Should().ContainSingle().Subject;
        run.Id.Should().Be(runId);
        run.Status.Should().Be(RetrainingRunStatus.Queued);
        (await QueryDbAsync(db => db.Set<AuditEntry>().SingleAsync())).Details
            .Should().Be("Category: 3 new of 3; Spam: 4 new of 4 (not spam 2, spam 2); executor GitHubActions");
        logs.Entries.Should().Contain(e => e.Category == ExecutorCategory && e.Level == LogLevel.Information
                                           && e.Message == $"Retraining run {runId} dispatched to the GitHub workflow retrain.yml.");
        TokenIsNeverLogged(logs);
    }

    [Theory]
    [InlineData("Owner")]
    [InlineData("Repo")]
    [InlineData("Workflow")]
    [InlineData("Ref")]
    [InlineData("Token")]
    public async Task Given_AGitHubSettingIsMissing_When_StartingRetraining_Then_Returns503AndQueuesNothing(string setting)
    {
        // Arrange
        await SeedFeedbackAsync([.. CategoryFeedback(CreatedAt), .. SpamFeedback(CreatedAt)]);
        var gitHub = new FakeGitHubHandler();
        await using var api = GitHubApi(gitHub, new CapturingLoggerProvider(),
            builder => builder.UseSetting($"Ml:Retraining:GitHub:{setting}", "  "));
        using var client = AdminClient(api);

        // Act
        var response = await client.PostAsync(StartUrl, null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem!.Code.Should().Be("Retraining.Disabled");
        problem.Detail.Should().Be("Retraining through GitHub Actions is not configured (Ml:Retraining:GitHub Owner, Repo, Workflow, Ref and Token).");
        (await RunsAsync()).Should().BeEmpty();
        (await QueryDbAsync(db => db.Set<AuditEntry>().CountAsync())).Should().Be(0);
        gitHub.Requests.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_GitHubRefusesTheDispatch_When_StartingRetraining_Then_Returns503AndTheRunIsFailed()
    {
        // Arrange
        await SeedFeedbackAsync([.. CategoryFeedback(CreatedAt), .. SpamFeedback(CreatedAt)]);
        var gitHub = new FakeGitHubHandler { Status = HttpStatusCode.UnprocessableEntity };
        var logs = new CapturingLoggerProvider();
        await using var api = GitHubApi(gitHub, logs);
        using var client = AdminClient(api);
        var before = DateTimeOffset.UtcNow;

        // Act
        var response = await client.PostAsync(StartUrl, null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        const string message = "GitHub refused to start the retraining workflow (HTTP 422).";
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem!.Code.Should().Be("Retraining.DispatchFailed");
        problem.Detail.Should().Be(message);

        var run = (await RunsAsync()).Should().ContainSingle().Subject;
        run.Status.Should().Be(RetrainingRunStatus.Failed);
        run.Error.Should().Be(message);
        run.StartedAt.Should().BeNull();
        run.FinishedAt.Should().BeOnOrAfter(before.ToMicroseconds()).And.BeOnOrBefore(DateTimeOffset.UtcNow);
        (await QueryDbAsync(db => db.Set<AuditEntry>().SingleAsync())).Action.Should().Be(AuditAction.ModelRetrainingStarted);
        gitHub.Requests.Should().ContainSingle();
        logs.Entries.Should().Contain(e => e.Category == ExecutorCategory && e.Level == LogLevel.Error
                                           && e.Message == $"GitHub refused the dispatch of retraining run {run.Id} with HTTP 422.");
        TokenIsNeverLogged(logs);
    }

    public static TheoryData<string> Unreachable => new() { nameof(HttpRequestException), nameof(TaskCanceledException) };

    [Theory]
    [MemberData(nameof(Unreachable))]
    public async Task Given_GitHubCannotBeReached_When_StartingRetraining_Then_Returns503AndTheRunIsFailed(string exception)
    {
        // Arrange
        await SeedFeedbackAsync([.. CategoryFeedback(CreatedAt), .. SpamFeedback(CreatedAt)]);
        var gitHub = new FakeGitHubHandler
        {
            Exception = exception == nameof(HttpRequestException)
                ? new HttpRequestException("No such host is known.")
                : new TaskCanceledException("The request timed out.")
        };
        var logs = new CapturingLoggerProvider();
        await using var api = GitHubApi(gitHub, logs);
        using var client = AdminClient(api);

        // Act
        var response = await client.PostAsync(StartUrl, null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        const string message = "GitHub could not be reached to start the retraining workflow.";
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem!.Code.Should().Be("Retraining.DispatchFailed");
        problem.Detail.Should().Be(message);
        var run = (await RunsAsync()).Should().ContainSingle().Subject;
        run.Status.Should().Be(RetrainingRunStatus.Failed);
        run.Error.Should().Be(message);
        logs.Entries.Should().Contain(e => e.Category == ExecutorCategory && e.Level == LogLevel.Error
                                           && e.Message == $"GitHub could not be reached to dispatch retraining run {run.Id} ({exception}).");
        TokenIsNeverLogged(logs);
    }

    [Fact]
    public async Task Given_IncompleteSettings_When_DispatchingDirectly_Then_ReturnsDisabledWithoutCallingGitHub()
    {
        // Arrange: the start handler never dispatches when Unavailable() answers, so this branch is only reachable directly.
        var gitHub = new FakeGitHubHandler();
        using var http = new HttpClient(gitHub);
        var executor = new GitHubActionsRetrainingExecutor(
            http, Options.Create(new RetrainingOptions()), NullLogger<GitHubActionsRetrainingExecutor>.Instance);

        // Act
        var result = await executor.DispatchAsync(Guid.NewGuid(), CancellationToken.None);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(executor.Unavailable());
        result.Error.Code.Should().Be("Retraining.Disabled");
        gitHub.Requests.Should().BeEmpty();
        (await RunsAsync()).Should().BeEmpty();
    }

    [Fact]
    public async Task Given_RetrainingSwitchedOff_When_DispatchingDirectly_Then_ReturnsTheDisabledError()
    {
        // Arrange: the same, for the executor registered when Ml:Retraining:Enabled is false.
        var executor = new DisabledRetrainingExecutor();

        // Act
        var result = await executor.DispatchAsync(Guid.NewGuid(), CancellationToken.None);

        // Assert
        result.Error.Should().Be(new Error("Retraining.Disabled",
            "Retraining is switched off on this server (Ml:Retraining:Enabled).", ErrorType.Unavailable));
        (await RunsAsync()).Should().BeEmpty();
    }

    [Fact]
    public async Task Given_ABaseUrlEndingWithASlash_When_ConfiguringTheClient_Then_ItIsUsedAsItIs()
    {
        // Arrange
        using var http = new HttpClient();
        var gitHub = new GitHubRetrainingOptions { ApiBaseUrl = "https://api.github.com/" };

        // Act
        GitHubActionsRetrainingExecutor.Configure(http, gitHub);

        // Assert
        http.BaseAddress.Should().Be(new Uri("https://api.github.com/"));
        http.Timeout.Should().Be(TimeSpan.FromSeconds(20));
        (await RunsAsync()).Should().BeEmpty();
    }
}
