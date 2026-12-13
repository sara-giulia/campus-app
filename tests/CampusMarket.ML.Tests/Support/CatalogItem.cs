extern alias api;

using api::CampusMarket.Api.Domain.Listings;

namespace CampusMarket.ML.Tests.Support;

public sealed record CatalogItem(Listing Listing, string Label);
