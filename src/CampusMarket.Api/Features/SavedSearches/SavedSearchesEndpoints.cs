using CampusMarket.Api.Features.SavedSearches.CreateSavedSearch;
using CampusMarket.Api.Features.SavedSearches.DeleteSavedSearch;
using CampusMarket.Api.Features.SavedSearches.GetMySavedSearches;

namespace CampusMarket.Api.Features.SavedSearches;

public static class SavedSearchesEndpoints
{
    public static IEndpointRouteBuilder MapSavedSearchesEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/members/me/saved-searches");   // => /api/v1/members/me/saved-searches

        CreateSavedSearchEndpoint.Map(group);
        GetMySavedSearchesEndpoint.Map(group);
        DeleteSavedSearchEndpoint.Map(group);

        return app;
    }
}
