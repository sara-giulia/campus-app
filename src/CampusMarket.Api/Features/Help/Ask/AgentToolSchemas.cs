using CampusMarket.Api.Common.Help;

namespace CampusMarket.Api.Features.Help.Ask;

// The tool schemas the agent is allowed to call. Names must stay in sync with the dispatcher
// switch in AskHelpHandler.ExecuteToolAsync — the handler throws on an unknown tool. Parameter
// schemas are a JSON Schema literal; the enum values mirror the Category and Condition enums
// in Domain.Listings, so a drift is caught by the unit test that asserts the names match.
internal static class AgentToolSchemas
{
    public const string SearchListings = "search_listings";
    public const string GetSimilarListings = "get_similar_listings";
    public const string GetMyListings = "get_my_listings";
    public const string GetListingDetails = "get_listing_details";

    public static IReadOnlyList<AgentToolSchema> ForLoggedInUser { get; } = BuildAll(includeMyListings: true);

    public static IReadOnlyList<AgentToolSchema> ForAnonymousUser { get; } = BuildAll(includeMyListings: false);

    private static IReadOnlyList<AgentToolSchema> BuildAll(bool includeMyListings)
    {
        var tools = new List<AgentToolSchema>
        {
            new(SearchListings,
                "Full-text search across ACTIVE listings on CampusMarket. Use for 'do you have X?', 'aveți Y?', 'caut Z'. Never invent results — only return what this tool gives back.",
                """
                {
                  "type": "object",
                  "properties": {
                    "query": { "type": "string", "description": "Search text, typically the product name the user asked about." },
                    "category": {
                      "type": "string",
                      "description": "Optional category filter. One of Textbook, Notes, Electronics, LabEquipment, Other.",
                      "enum": ["Textbook", "Notes", "Electronics", "LabEquipment", "Other"]
                    },
                    "minPrice": { "type": "number", "description": "Optional minimum price in RON." },
                    "maxPrice": { "type": "number", "description": "Optional maximum price in RON." }
                  },
                  "required": ["query"]
                }
                """),

            new(GetSimilarListings,
                "Up to five ACTIVE listings most similar to a specific one. Use ONLY with a listing id that came from a prior search_listings or get_listing_details call in this turn — never invent an id.",
                """
                {
                  "type": "object",
                  "properties": {
                    "listingId": { "type": "string", "description": "The listing's GUID, exactly as it appeared in a previous tool result." }
                  },
                  "required": ["listingId"]
                }
                """),

            new(GetListingDetails,
                "Full details (title, category, condition, price, description, status) for one listing. Use ONLY with a listing id that already appeared in a tool result this turn.",
                """
                {
                  "type": "object",
                  "properties": {
                    "listingId": { "type": "string", "description": "The listing's GUID." }
                  },
                  "required": ["listingId"]
                }
                """),
        };

        if (includeMyListings)
        {
            tools.Add(new AgentToolSchema(
                GetMyListings,
                "The current logged-in user's own listings (any status, newest first). Call ONLY when the user asks about their own stuff ('my listings', 'anunțurile mele').",
                """
                {
                  "type": "object",
                  "properties": {}
                }
                """));
        }

        return tools;
    }
}
