using CampusMarket.Api.Common.CQRS;

namespace CampusMarket.Api.Features.SavedSearches.CheckSavedSearches;

// A system job (SavedSearchAlertService), not called by a user. The result is the number of notifications sent.
public sealed record CheckSavedSearchesCommand() : ICommand<int>;
