namespace CampusMarket.Api.Common.Search;

// A listing of the same seller is "almost identical" to a draft when the cosine of their vectors
// (EmbeddingGemma, the search by meaning) reaches Threshold. Configured in appsettings.json as
// Ml:Duplicates:Threshold. 0.88 was measured on ml/data/listings.csv and the demo seed: no pair of
// different items reached it (the closest was 0.787), while ~95% of the reposts with changed capitals or
// a typo and ~80% of those with a slightly edited description did.
public sealed class DuplicateListingOptions
{
    public const string SectionName = "Ml:Duplicates";

    public double Threshold { get; set; } = 0.88;
}
