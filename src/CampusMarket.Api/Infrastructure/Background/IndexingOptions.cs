namespace CampusMarket.Api.Infrastructure.Background;

// Section "Search:Indexing", read by the search-by-photo indexing (PeriodicIndexServiceBase and
// ListingTitleIndexer). Period: time between two passes of ListingPhotoIndexService and
// ListingTitleIndexService. TitleBatchSize: most titles ListingTitleIndexer embeds in one pass, so a cold
// start with thousands of listings does not block the service on its first job. Options instead of statics,
// so a test host sets them for itself without touching the other hosts running in parallel.
public sealed class IndexingOptions
{
    public const string SectionName = "Search:Indexing";

    public TimeSpan Period { get; set; } = TimeSpan.FromMinutes(1);
    public int TitleBatchSize { get; set; } = 200;
}
