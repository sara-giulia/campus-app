namespace CampusMarket.Api.Common.Search;

public static class SemanticMatchSelection
{
    public static IReadOnlyList<SemanticMatch> Select(IEnumerable<SemanticMatch> scored, SemanticSelectionRules rules)
    {
        var ordered = scored
            .Where(m => m.Similarity >= rules.MinSimilarity)
            .OrderByDescending(m => m.Similarity)
            .ThenBy(m => m.ListingId)
            .ToList();
        if (ordered.Count == 0)
            return [];

        var lowest = ordered[0].Similarity - rules.MaxDistanceFromBest;
        return ordered.TakeWhile(m => m.Similarity >= lowest).Take(rules.MaxResults).ToList();
    }
}
