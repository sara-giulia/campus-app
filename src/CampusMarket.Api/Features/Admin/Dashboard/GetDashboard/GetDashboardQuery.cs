using CampusMarket.Api.Common.CQRS;

namespace CampusMarket.Api.Features.Admin.Dashboard.GetDashboard;

// Admins only (the endpoint needs the "Admin" policy). Period is today, 7d or 30d; null or empty means 7d.
public sealed record GetDashboardQuery(string? Period) : IQuery<GetDashboardResponse>
{
    public const string Today = "today";
    public const string SevenDays = "7d";
    public const string ThirtyDays = "30d";
    public const string DefaultPeriod = SevenDays;
}
