using CampusMarket.Api.Domain.ModelVersions;

namespace CampusMarket.Api.Common.ML;

// Where a retraining runs: InProcess in a background service of the API (local, Development, integration tests),
// GitHubActions in the retrain.yml workflow (production on Render, which has too little memory and CPU).
public enum RetrainingExecutorKind
{
    InProcess,
    GitHubActions
}

// Ml:Retraining. The Token is a secret: it only comes from the environment (Ml__Retraining__GitHub__Token)
// and is never logged.
public sealed class RetrainingOptions
{
    public const string SectionName = "Ml:Retraining";

    public bool Enabled { get; set; }

    public RetrainingExecutorKind Executor { get; set; } = RetrainingExecutorKind.InProcess;

    // The folder with listings.csv and external.csv, relative to the API binaries (the csproj copies them to
    // ml-data/) or absolute (the workflow, the integration tests with a small fixture).
    public string DataPath { get; set; } = "ml-data";

    // Every training example is added this many times to the train part (listings.csv has thousands of rows).
    public int FeedbackWeight { get; set; } = 5;

    // The share of the examples (by a stable hash of the listing id) kept out of training and only reported.
    public int FeedbackHoldoutPercent { get; set; } = 20;

    public int MinNewExamples { get; set; } = 20;
    public int MinSpamPerLabel { get; set; } = 5;
    public int MinCategoryExamples { get; set; } = 10;

    // A run still Queued after this many minutes becomes Failed (the worker never picked it up).
    public int QueuedTimeoutMinutes { get; set; } = 15;

    // GitHubActions only: a run still Running after this many minutes becomes Failed (the workflow died without
    // telling the database). The in-process runs end with the API instead (Interrupted at the next start).
    public int RunningTimeoutMinutes { get; set; } = 90;

    public QualityGateTolerances Gate { get; set; } = new();

    public GitHubRetrainingOptions GitHub { get; set; } = new();

    public RetrainingMinimums Minimums => new(MinNewExamples, MinSpamPerLabel, MinCategoryExamples);

    public TimeSpan QueuedTimeout => TimeSpan.FromMinutes(QueuedTimeoutMinutes);

    public TimeSpan RunningTimeout => TimeSpan.FromMinutes(RunningTimeoutMinutes);
}

public sealed class GitHubRetrainingOptions
{
    public string ApiBaseUrl { get; set; } = "https://api.github.com/";
    public string Owner { get; set; } = string.Empty;
    public string Repo { get; set; } = string.Empty;
    public string Workflow { get; set; } = string.Empty;
    public string Ref { get; set; } = string.Empty;
    public string Token { get; set; } = string.Empty;

    public bool IsComplete =>
        !string.IsNullOrWhiteSpace(Owner) && !string.IsNullOrWhiteSpace(Repo) && !string.IsNullOrWhiteSpace(Workflow)
        && !string.IsNullOrWhiteSpace(Ref) && !string.IsNullOrWhiteSpace(Token);
}
