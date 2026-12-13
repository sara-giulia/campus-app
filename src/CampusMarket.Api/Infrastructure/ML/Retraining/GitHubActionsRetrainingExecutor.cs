using System.Net.Http.Headers;
using System.Net.Http.Json;
using CampusMarket.Api.Common.ML;
using CampusMarket.Api.Domain.Common;
using Microsoft.Extensions.Options;

namespace CampusMarket.Api.Infrastructure.ML.Retraining;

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
