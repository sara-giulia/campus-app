namespace CampusMarket.Api.Features.Help.Ask;

// Wire request: the user's new message plus the browser-side history. History turns are plain
// user / assistant text; tool calls from earlier turns are NOT replayed — each turn runs its
// own tool loop from scratch so a stale tool result never leaks through.
public sealed record AskHelpRequest(
    string Message,
    IReadOnlyList<AskHelpHistoryTurn>? History = null,
    // "ro" or "en"; drives the "mirror the user's language" rule in the system prompt.
    // Null means auto.
    string? Lang = null);

public sealed record AskHelpHistoryTurn(AskHelpHistoryRole Role, string Text);

public enum AskHelpHistoryRole
{
    User,
    Assistant,
}
