using System.Text.Json;
using System.Text.Json.Serialization;
using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Help;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Listings;
using Microsoft.Extensions.Options;

namespace CampusMarket.Api.Features.Help.Ask;

// The one request-side handler of the chat feature. It:
//  1. builds the system prompt (hard scope + nu halucina) with the current user context;
//  2. seeds the conversation with the history the browser sent plus the new user message;
//  3. drives the tool-loop: call the agent, run any tool calls, append responses, repeat;
//  4. returns the final text plus every listing the tools surfaced, so the chat can render
//     clickable cards without a second round trip.
//
// Tools talk to the Listings repository directly (never through other feature slices' handlers),
// so the architecture test that forbids a Feature from depending on Infrastructure still holds
// and the CQRS rule "a handler does not call another handler" is preserved. Only Active listings
// are offered to the agent: drafts, hidden, sold and reserved ones never show up as "cards".
public sealed class AskHelpHandler(
    ICampusMarketAgent agent,
    IListingRepository listings,
    IOptions<AgentOptions> options)
    : IQueryHandler<AskHelpQuery, AskHelpResponse>
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    public async Task<Result<AskHelpResponse>> HandleAsync(AskHelpQuery query, CancellationToken ct)
    {
        var message = (query.Message ?? string.Empty).Trim();
        if (string.IsNullOrEmpty(message))
            return Result<AskHelpResponse>.Failure(Error.Validation("Help.EmptyMessage", "The message is empty."));

        if (message.Length > MaxMessageLength)
            return Result<AskHelpResponse>.Failure(Error.Validation("Help.MessageTooLong", $"The message must be at most {MaxMessageLength} characters."));

        var systemPrompt = AskHelpSystemPrompt.Build(query.ViewerId is not null, query.ViewerId, query.Lang);
        var tools = query.ViewerId is not null
            ? AgentToolSchemas.ForLoggedInUser
            : AgentToolSchemas.ForAnonymousUser;

        var messages = new List<AgentMessage>(query.History.Count + 1);
        foreach (var turn in query.History)
        {
            var role = turn.Role == AskHelpHistoryRole.User ? AgentMessageRole.User : AgentMessageRole.Model;
            messages.Add(new AgentMessage(role, Text: turn.Text ?? string.Empty));
        }
        messages.Add(new AgentMessage(AgentMessageRole.User, Text: message));

        var surfacedListings = new Dictionary<Guid, AskHelpListing>();
        var maxIterations = Math.Max(1, options.Value.MaxToolIterations);

        for (var iteration = 0; iteration < maxIterations; iteration++)
        {
            AgentReply reply;
            try
            {
                reply = await agent.GenerateAsync(new AgentRequest(systemPrompt, messages, tools), ct);
            }
            catch (HttpRequestException)
            {
                return Result<AskHelpResponse>.Failure(Error.Unavailable("Help.AgentUnavailable", "The help assistant is temporarily unavailable. Please try again."));
            }

            if (reply.ToolCalls.Count == 0)
            {
                var text = string.IsNullOrWhiteSpace(reply.Text)
                    ? FallbackReply(query.Lang)
                    : reply.Text!.Trim();
                return new AskHelpResponse(text, surfacedListings.Values.ToArray());
            }

            messages.Add(new AgentMessage(AgentMessageRole.Model, ToolCalls: reply.ToolCalls));

            foreach (var call in reply.ToolCalls)
            {
                var toolResultJson = await ExecuteToolAsync(call, query.ViewerId, surfacedListings, ct);
                messages.Add(new AgentMessage(
                    AgentMessageRole.ToolResponse,
                    ToolResponse: new AgentToolResponse(call.Name, toolResultJson)));
            }
        }

        // Ran out of iterations — do not invent a final answer, say so.
        return new AskHelpResponse(FallbackReply(query.Lang), surfacedListings.Values.ToArray());
    }

    private async Task<string> ExecuteToolAsync(
        AgentToolCall call,
        Guid? viewerId,
        Dictionary<Guid, AskHelpListing> surfaced,
        CancellationToken ct) => call.Name switch
        {
            AgentToolSchemas.SearchListings => await RunSearchListings(call.ArgumentsJson, surfaced, ct),
            AgentToolSchemas.GetSimilarListings => await RunGetSimilar(call.ArgumentsJson, surfaced, ct),
            AgentToolSchemas.GetMyListings => await RunMyListings(viewerId, surfaced, ct),
            AgentToolSchemas.GetListingDetails => await RunGetDetails(call.ArgumentsJson, surfaced, ct),
            _ => Serialize(new { error = $"Unknown tool '{call.Name}'. Do not invent one." }),
        };

    private async Task<string> RunSearchListings(
        string argsJson,
        Dictionary<Guid, AskHelpListing> surfaced,
        CancellationToken ct)
    {
        var args = JsonSerializer.Deserialize<SearchListingsArgs>(argsJson, JsonOptions) ?? new SearchListingsArgs();
        if (string.IsNullOrWhiteSpace(args.Query))
            return Serialize(new { error = "query is required" });

        var category = ParseCategory(args.Category);
        var all = await listings.GetAllAsync(ct);
        var matches = all
            .Where(l => l.Status == ListingStatus.Active)
            .Where(l => IsReady(l))
            .Where(l => l.Title.Contains(args.Query, StringComparison.OrdinalIgnoreCase))
            .Where(l => category is null || l.Category == category)
            .Where(l => args.MinPrice is null || l.Price!.Amount >= args.MinPrice)
            .Where(l => args.MaxPrice is null || l.Price!.Amount <= args.MaxPrice)
            .OrderByDescending(l => l.CreatedAt)
            .ThenBy(l => l.Id)
            .Take(MaxResults)
            .Select(ToSummary)
            .ToList();

        foreach (var item in matches)
            TrackListing(surfaced, item);
        return Serialize(new { items = matches, totalCount = matches.Count });
    }

    private async Task<string> RunGetSimilar(
        string argsJson,
        Dictionary<Guid, AskHelpListing> surfaced,
        CancellationToken ct)
    {
        var args = JsonSerializer.Deserialize<ListingIdArgs>(argsJson, JsonOptions) ?? new ListingIdArgs();
        if (!Guid.TryParse(args.ListingId, out var id))
            return Serialize(new { error = "listingId must be a GUID that came from a previous tool result" });

        var target = await listings.GetByIdAsync(id, ct);
        if (target is null || target.Category is null || target.Price is null)
            return Serialize(new { error = "Listing not found." });

        var targetPrice = target.Price.Amount;
        var all = await listings.GetAllAsync(ct);
        var matches = all
            .Where(l => l.Id != target.Id)
            .Where(l => l.Status == ListingStatus.Active)
            .Where(l => IsReady(l))
            .Where(l => l.Category == target.Category)
            .OrderBy(l => Math.Abs(l.Price!.Amount - targetPrice))
            .ThenByDescending(l => l.CreatedAt)
            .Take(MaxResults)
            .Select(ToSummary)
            .ToList();

        foreach (var item in matches)
            TrackListing(surfaced, item);
        return Serialize(new { items = matches });
    }

    private async Task<string> RunMyListings(
        Guid? viewerId,
        Dictionary<Guid, AskHelpListing> surfaced,
        CancellationToken ct)
    {
        if (viewerId is null)
            return Serialize(new { error = "The user is not logged in. Tell them to sign in first; do not invent listings." });

        var mine = await listings.GetActiveBySellerAsync(viewerId.Value, ct);
        var items = mine
            .Where(l => IsReady(l))
            .Take(MaxMyListings)
            .Select(ToSummary)
            .ToList();
        foreach (var item in items)
            TrackListing(surfaced, item);
        return Serialize(new { items });
    }

    private async Task<string> RunGetDetails(
        string argsJson,
        Dictionary<Guid, AskHelpListing> surfaced,
        CancellationToken ct)
    {
        var args = JsonSerializer.Deserialize<ListingIdArgs>(argsJson, JsonOptions) ?? new ListingIdArgs();
        if (!Guid.TryParse(args.ListingId, out var id))
            return Serialize(new { error = "listingId must be a GUID" });

        var listing = await listings.GetByIdAsync(id, ct);
        if (listing is null)
            return Serialize(new { error = "Listing not found." });

        if (IsReady(listing))
        {
            TrackListing(surfaced, new ListingSummary(
                listing.Id, listing.Title, listing.Category!.Value, listing.Condition!.Value, listing.Price!.Amount));
        }

        return Serialize(new
        {
            id = listing.Id,
            title = listing.Title,
            category = listing.Category?.ToString(),
            condition = listing.Condition?.ToString(),
            price = listing.Price?.Amount,
            status = listing.Status.ToString(),
            description = listing.Description,
        });
    }

    // True when the listing has the three fields a card needs: category, condition and price.
    // A draft can miss any of them, so this guards every projection.
    private static bool IsReady(Listing listing) =>
        listing.Category is not null && listing.Condition is not null && listing.Price is not null;

    private static ListingSummary ToSummary(Listing listing) => new(
        listing.Id, listing.Title, listing.Category!.Value, listing.Condition!.Value, listing.Price!.Amount);

    private static void TrackListing(Dictionary<Guid, AskHelpListing> surfaced, ListingSummary summary)
    {
        if (surfaced.ContainsKey(summary.Id))
            return;
        surfaced[summary.Id] = new AskHelpListing(summary.Id, summary.Title, summary.Category, summary.Condition, summary.Price);
    }

    private static Category? ParseCategory(string? raw) =>
        !string.IsNullOrWhiteSpace(raw) && Enum.TryParse<Category>(raw, ignoreCase: true, out var value)
            ? value
            : null;

    private static string Serialize(object payload) =>
        JsonSerializer.Serialize(payload, JsonOptions);

    private static string FallbackReply(string? lang) =>
        string.Equals(lang, "en", StringComparison.OrdinalIgnoreCase)
            ? "I don't know."
            : "Nu știu.";

    private const int MaxMessageLength = 2000;
    private const int MaxResults = 5;
    private const int MaxMyListings = 10;

    private sealed class SearchListingsArgs
    {
        public string? Query { get; set; }
        public string? Category { get; set; }
        public decimal? MinPrice { get; set; }
        public decimal? MaxPrice { get; set; }
    }

    private sealed class ListingIdArgs
    {
        public string? ListingId { get; set; }
    }

    private sealed record ListingSummary(Guid Id, string Title, Category Category, Condition Condition, decimal Price);
}
