using CampusMarket.Api.Domain.Listings;

namespace CampusMarket.Api.Common.Pricing;

// Post-confirm price-feedback bookkeeping shared by ConfirmSaleHandler (seller-driven) and
// ConfirmPickupHandler (buyer QR-driven). The sale itself is already confirmed by the caller
// above the call site — a suggester throw or an empty suggestion (<= 0) only means we skip
// this feedback row, never that we lose the sale.
internal static partial class SaleRecording
{
    public static void TryRecord(
        Listing listing, decimal soldPrice, DateTimeOffset now,
        IPriceSuggester suggester, ISaleRecordRepository saleRecords, ILogger logger)
    {
        int suggested;
        try
        {
            // A confirmed listing was published, so it has a category and a condition.
            suggested = suggester.Suggest(listing.Title, listing.Description, listing.Category!.Value, listing.Condition!.Value);
        }
        catch (Exception ex)
        {
            LogSuggesterFailed(logger, ex);
            return;
        }

        if (suggested <= 0)
        {
            LogSuggesterReturnedNothing(logger, listing.Id);
            return;
        }

        var record = SaleRecord.Create(
            listing.Id, listing.Category!.Value, listing.Condition!.Value,
            suggestedPrice: suggested,
            soldPrice: soldPrice,
            soldAt: now);

        saleRecords.Add(record.Value);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Price suggester threw while recording a sale; no SaleRecord saved for this confirmation.")]
    private static partial void LogSuggesterFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Price suggester returned no usable suggestion (<= 0) for listing {ListingId}; no SaleRecord saved.")]
    private static partial void LogSuggesterReturnedNothing(ILogger logger, Guid listingId);
}
