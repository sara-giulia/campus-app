using CampusMarket.Api.Domain.Common;

namespace CampusMarket.Api.Features.Admin.Dashboard;

internal static class DashboardErrors
{
    public static Error InvalidPeriod(string period, IEnumerable<string> allowed) =>
        Error.Validation("Dashboard.InvalidPeriod",
            $"Period '{period}' is not valid; use one of: {string.Join(", ", allowed)}.");
}
