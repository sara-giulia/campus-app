namespace CampusMarket.Api.Features.SavedSearches.CheckSavedSearches;

// How often SavedSearchAlertService checks the saved searches for new listings.
public sealed class SavedSearchAlertOptions
{
    public const string SectionName = "SavedSearchAlerts";

    public bool Enabled { get; set; } = true;

    public TimeSpan Interval { get; set; } = TimeSpan.FromMinutes(5);
}
