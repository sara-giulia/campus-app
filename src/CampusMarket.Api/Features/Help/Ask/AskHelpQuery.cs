using CampusMarket.Api.Common.CQRS;

namespace CampusMarket.Api.Features.Help.Ask;

// One chat turn: the user's new message, the running history (text-only, see AskHelpRequest),
// the viewer when logged in, and the UI language. No DB writes — the handler only orchestrates
// the agent's tool loop, so this is a query.
public sealed record AskHelpQuery(
    string Message,
    IReadOnlyList<AskHelpHistoryTurn> History,
    Guid? ViewerId,
    string? Lang) : IQuery<AskHelpResponse>;
