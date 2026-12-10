using CampusMarket.Api.Features.WeeklyDigest.UpdateMyWeeklyDigest;

namespace CampusMarket.Api.Features.WeeklyDigest;

public static class WeeklyDigestEndpoints
{
    public static IEndpointRouteBuilder MapWeeklyDigestEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/members/me/weekly-digest");   // => /api/v1/members/me/weekly-digest

        UpdateMyWeeklyDigestEndpoint.Map(group);

        return app;
    }
}
