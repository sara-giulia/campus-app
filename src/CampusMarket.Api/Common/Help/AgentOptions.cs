namespace CampusMarket.Api.Common.Help;

// The chat-agent configuration. ApiKey is read from the Gemini__ApiKey environment variable
// (or user secrets in Development), never from a committed appsettings file. Model picks the
// generateContent model; the default fits the free-tier quota.
public sealed class AgentOptions
{
    public const string SectionName = "Gemini";

    public string ApiKey { get; set; } = string.Empty;

    public string Model { get; set; } = "gemini-3.5-flash-lite";

    public int MaxToolIterations { get; set; } = 4;
}
