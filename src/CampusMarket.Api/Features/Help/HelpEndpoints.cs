using CampusMarket.Api.Features.Help.Ask;

namespace CampusMarket.Api.Features.Help;

public static class HelpEndpoints
{
    public static IEndpointRouteBuilder MapHelpEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/help");   // => /api/v1/help

        AskHelpEndpoint.Map(group);

        return app;
    }
}
