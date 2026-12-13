namespace CampusMarket.Api.Common.ML;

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
