using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Email;
using CampusMarket.Api.Domain.Blocks;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Favorites;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Domain.Notifications;
using CampusMarket.Api.Domain.Offers;
using Microsoft.Extensions.Options;

namespace CampusMarket.Api.Features.WeeklyDigest.SendWeeklyDigests;

// For every member who opted in and whose week is over (Member.IsDigestDue), gathers what happened since
// the period started: favorites whose price changed, the listings announced for their saved searches and
// still on sale, and their own offers that were turned down. Then the next period starts, and the email
// goes out only when there is something in it.
public sealed partial class SendWeeklyDigestsHandler(
    IMemberRepository members,
    IFavoriteRepository favorites,
    INotificationRepository notifications,
    IOfferRepository offers,
    IListingRepository listings,
    IMemberBlockRepository blocks,
    IUnitOfWork unitOfWork,
    IEmailSender emailSender,
    IOptions<FrontendOptions> frontendOptions,
    TimeProvider timeProvider,
    ILogger<SendWeeklyDigestsHandler> logger)
    : ICommandHandler<SendWeeklyDigestsCommand, int>
{
    public async Task<Result<int>> HandleAsync(SendWeeklyDigestsCommand command, CancellationToken ct)
    {
        var now = timeProvider.GetUtcNow();
        var due = await members.GetDigestDueAsync(now, ct);
        if (due.Count == 0)
            return 0;

        // A suspended member gets nothing and keeps their period: the digest after they come back covers it.
        var suspendedIds = await members.GetSuspendedIdsAsync(now, ct);
        var recipients = due.Where(m => !suspendedIds.Contains(m.Id)).ToList();
        if (recipients.Count == 0)
            return 0;

        var listingsById = (await listings.GetAllAsync(ct)).ToDictionary(l => l.Id);
        var digests = new List<(Member Member, WeeklyDigestContent Content)>();

        foreach (var member in recipients)
        {
            var since = member.DigestPeriodStart!.Value;
            var blockedIds = await blocks.GetBlockedIdsAsync(member.Id, ct);
            bool OnSale(Listing listing) =>
                listing.Status == ListingStatus.Active
                && !suspendedIds.Contains(listing.SellerId)
                && !blockedIds.Contains(listing.SellerId);

            var content = new WeeklyDigestContent(
                member.Name,
                await PriceChangesAsync(member.Id, listingsById, OnSale, ct),
                await NewListingsAsync(member.Id, since, listingsById, OnSale, ct),
                await LostOffersAsync(member.Id, since, listingsById, ct));

            member.StartNextDigestPeriod(now);
            members.Update(member);
            if (!content.IsEmpty)
                digests.Add((member, content));
        }

        await unitOfWork.CommitAsync(ct);

        // The emails go out only after the new periods are saved, so a digest is never sent twice for the same
        // week. A failed email is logged and does not stop the others.
        var baseUrl = frontendOptions.Value.BaseUrl;
        var sent = 0;
        foreach (var (member, content) in digests)
        {
            if (await TrySendAsync(member, content, baseUrl, ct))
                sent++;
        }

        return sent;
    }

    // An Active listing always has a price (Publish requires it), hence listing.Price! below.
    // The favorites still on sale whose price is not the one the member last saw. Only those are updated:
    // a listing that is reserved or hidden now is compared again when it is back on sale.
    private async Task<IReadOnlyList<DigestPriceChange>> PriceChangesAsync(
        Guid memberId, Dictionary<Guid, Listing> listingsById, Func<Listing, bool> onSale, CancellationToken ct)
    {
        var changes = new List<DigestPriceChange>();
        foreach (var favorite in await favorites.GetByMemberForUpdateAsync(memberId, ct))
        {
            if (!listingsById.TryGetValue(favorite.ListingId, out var listing) || !onSale(listing))
                continue;

            var price = listing.Price!.Amount;
            if (favorite.TakePriceChange(price) is { } oldPrice)
                changes.Add(new DigestPriceChange(listing.Id, listing.Title, oldPrice, price));
        }

        return changes;
    }

    private async Task<IReadOnlyList<DigestListing>> NewListingsAsync(
        Guid memberId, DateTimeOffset since, Dictionary<Guid, Listing> listingsById, Func<Listing, bool> onSale,
        CancellationToken ct)
    {
        var listingIds = await notifications.GetListingIdsAsync(memberId, NotificationType.SavedSearchMatch, since, ct);
        return listingIds
            .Select(id => listingsById.GetValueOrDefault(id))
            .Where(listing => listing is not null && onSale(listing))
            .Select(listing => new DigestListing(listing!.Id, listing.Title, listing.Price!.Amount))
            .ToList();
    }

    // A lost offer is shown even when the listing is no longer on sale (it was often reserved by someone else);
    // only an offer whose listing was deleted is left out, since there is nothing to link to.
    private async Task<IReadOnlyList<DigestLostOffer>> LostOffersAsync(
        Guid memberId, DateTimeOffset since, Dictionary<Guid, Listing> listingsById, CancellationToken ct)
    {
        var lost = await offers.GetLostByBuyerAsync(memberId, since, ct);
        return lost
            .Where(offer => listingsById.ContainsKey(offer.ListingId))
            .Select(offer => new DigestLostOffer(offer.ListingId, listingsById[offer.ListingId].Title, offer.Amount))
            .ToList();
    }

    private async Task<bool> TrySendAsync(Member member, WeeklyDigestContent content, string baseUrl, CancellationToken ct)
    {
        try
        {
            await emailSender.SendHtmlAsync(
                member.Email.Value,
                WeeklyDigestEmail.Subject,
                WeeklyDigestEmail.Text(content, baseUrl),
                WeeklyDigestEmail.Html(content, baseUrl),
                ct);
            return true;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LogEmailFailed(logger, member.Id, ex);
            return false;
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Weekly digest email for member {MemberId} could not be sent.")]
    private static partial void LogEmailFailed(ILogger logger, Guid memberId, Exception exception);
}
