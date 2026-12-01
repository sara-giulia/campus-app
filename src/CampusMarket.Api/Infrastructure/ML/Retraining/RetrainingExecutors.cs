using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Threading.Channels;
using CampusMarket.Api.Common.ML;
using CampusMarket.Api.Domain.Common;
using Microsoft.Extensions.Options;

namespace CampusMarket.Api.Infrastructure.ML.Retraining;

internal static class RetrainingExecutorErrors
{
    public static Error Disabled(string why) => Error.Unavailable("Retraining.Disabled", why);

    public static Error DispatchFailed(string why) => Error.Unavailable("Retraining.DispatchFailed", why);
}

// Ml:Retraining:Enabled is false: every start is a 503.
public sealed class DisabledRetrainingExecutor : IRetrainingExecutor
{
    public Error? Unavailable() =>
        RetrainingExecutorErrors.Disabled("Retraining is switched off on this server (Ml:Retraining:Enabled).");

    public Task<Result<Guid>> DispatchAsync(Guid runId, CancellationToken ct) =>
        Task.FromResult(Result<Guid>.Failure(Unavailable()!));
}

// The queue between the start handler and InProcessRetrainingService: capacity 1, because at most one run is open.
public sealed class RetrainingQueue
{
    private readonly Channel<Guid> _channel = Channel.CreateBounded<Guid>(
        new BoundedChannelOptions(1) { SingleReader = true, FullMode = BoundedChannelFullMode.Wait });

    public bool TryEnqueue(Guid runId) => _channel.Writer.TryWrite(runId);

    // The channel is never completed: the read only ends with the cancellation of ct.
    public ValueTask<Guid> ReadAsync(CancellationToken ct) => _channel.Reader.ReadAsync(ct);
}

// InProcess: the run is trained by InProcessRetrainingService in this API process.
public sealed class InProcessRetrainingExecutor(RetrainingQueue queue, IOptions<RetrainingOptions> options) : IRetrainingExecutor
{
    public Error? Unavailable()
    {
        var dataPath = Path.Combine(AppContext.BaseDirectory, options.Value.DataPath);
        if (!File.Exists(Path.Combine(dataPath, "listings.csv")) || !File.Exists(Path.Combine(dataPath, "external.csv")))
            return RetrainingExecutorErrors.Disabled(
                "The training data (listings.csv and external.csv) is not on this server (Ml:Retraining:DataPath).");
        return null;
    }

    public Task<Result<Guid>> DispatchAsync(Guid runId, CancellationToken ct) =>
        Task.FromResult(queue.TryEnqueue(runId)
            ? Result<Guid>.Success(runId)
            : Result<Guid>.Failure(RetrainingExecutorErrors.DispatchFailed("The retraining queue is full.")));
}

// GitHubActions: POST /repos/{owner}/{repo}/actions/workflows/{workflow}/dispatches with the run id as input;
// the retrain.yml workflow runs ml/CampusMarket.ML.Retrainer, which moves the run on in the database.
// The token is only sent in the Authorization header and never logged.
public sealed partial class GitHubActionsRetrainingExecutor(
    HttpClient http,
    IOptions<RetrainingOptions> options,
    ILogger<GitHubActionsRetrainingExecutor> logger)
    : IRetrainingExecutor
{
    public const string RunIdInput = "run_id";

    public Error? Unavailable() =>
        options.Value.GitHub.IsComplete
            ? null
            : RetrainingExecutorErrors.Disabled(
                "Retraining through GitHub Actions is not configured (Ml:Retraining:GitHub Owner, Repo, Workflow, Ref and Token).");

    public async Task<Result<Guid>> DispatchAsync(Guid runId, CancellationToken ct)
    {
        var gitHub = options.Value.GitHub;
        if (!gitHub.IsComplete)
            return Result<Guid>.Failure(Unavailable()!);

        var path = $"repos/{Uri.EscapeDataString(gitHub.Owner.Trim())}/{Uri.EscapeDataString(gitHub.Repo.Trim())}" +
                   $"/actions/workflows/{Uri.EscapeDataString(gitHub.Workflow.Trim())}/dispatches";
        using var request = new HttpRequestMessage(HttpMethod.Post, path)
        {
            Content = JsonContent.Create(new
            {
                @ref = gitHub.Ref.Trim(),
                inputs = new Dictionary<string, string> { [RunIdInput] = runId.ToString() }
            })
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", gitHub.Token.Trim());

        try
        {
            using var response = await http.SendAsync(request, ct);
            if (response.IsSuccessStatusCode)
            {
                LogDispatched(logger, runId, gitHub.Workflow);
                return runId;
            }

            LogRefused(logger, runId, (int)response.StatusCode);
            return Result<Guid>.Failure(RetrainingExecutorErrors.DispatchFailed(
                $"GitHub refused to start the retraining workflow (HTTP {(int)response.StatusCode})."));
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            LogUnreachable(logger, runId, ex.GetType().Name);
            return Result<Guid>.Failure(RetrainingExecutorErrors.DispatchFailed("GitHub could not be reached to start the retraining workflow."));
        }
    }

    public static void Configure(HttpClient client, GitHubRetrainingOptions gitHub)
    {
        client.BaseAddress = new Uri(gitHub.ApiBaseUrl.EndsWith('/') ? gitHub.ApiBaseUrl : gitHub.ApiBaseUrl + "/");
        client.Timeout = TimeSpan.FromSeconds(20);
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        client.DefaultRequestHeaders.Add("X-GitHub-Api-Version", "2022-11-28");
        client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("CampusMarket-Retraining", "1.0"));
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Retraining run {RunId} dispatched to the GitHub workflow {Workflow}.")]
    private static partial void LogDispatched(ILogger logger, Guid runId, string workflow);

    [LoggerMessage(Level = LogLevel.Error, Message = "GitHub refused the dispatch of retraining run {RunId} with HTTP {Status}.")]
    private static partial void LogRefused(ILogger logger, Guid runId, int status);

    [LoggerMessage(Level = LogLevel.Error, Message = "GitHub could not be reached to dispatch retraining run {RunId} ({Error}).")]
    private static partial void LogUnreachable(ILogger logger, Guid runId, string error);
}
