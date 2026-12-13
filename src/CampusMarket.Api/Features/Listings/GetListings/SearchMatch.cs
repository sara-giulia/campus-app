namespace CampusMarket.Api.Features.Listings.GetListings;

// How a listing was found by the search: its title contains the searched words (Text), or only its
// meaning is close to the search (Meaning, from ISemanticSearch).
public enum SearchMatch { Text, Meaning }
