using CampusMarket.Api.Domain.Listings;

namespace CampusMarket.Api.Features.Help.Ask;

// What the chat panel renders: the agent's final text, plus any listings it referenced during
// its tool calls (frontend turns each into a clickable card). Listings carries NO URL: the
// frontend already knows how to fetch the cover photo from /listings/{id}/photos.
public sealed record AskHelpResponse(string Text, IReadOnlyList<AskHelpListing> Listings);

public sealed record AskHelpListing(
    Guid Id,
    string Title,
    Category Category,
    Condition Condition,
    decimal Price);
