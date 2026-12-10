using System.Globalization;
using System.Net;
using System.Text;

namespace CampusMarket.Api.Features.WeeklyDigest.SendWeeklyDigests;

// The weekly digest email, as plain text and as HTML with the same content. The server does not know the
// member's language, so it is in Romanian (the app's default), like the push notifications. Every text that
// comes from a member (their name, listing titles) is HTML-encoded in the HTML part.
internal static class WeeklyDigestEmail
{
    public const string Subject = "Rezumatul tău săptămânal CampusMarket";

    // A section shows at most this many items, then "și încă N".
    internal const int MaxItemsPerSection = 10;

    private const string PriceChangesTitle = "Favorite cu preț modificat";
    private const string NewListingsTitle = "Anunțuri noi din căutările salvate";
    private const string LostOffersTitle = "Oferte pierdute";

    public static string Text(WeeklyDigestContent content, string baseUrl)
    {
        var text = new StringBuilder();
        text.AppendLine(CultureInfo.InvariantCulture, $"Salut {content.MemberName},");
        text.AppendLine();
        text.AppendLine("Iată ce s-a întâmplat pe CampusMarket săptămâna aceasta.");

        AppendTextSection(text, PriceChangesTitle, content.PriceChanges, baseUrl, c => c.ListingId,
            c => $"{c.Title}: {Lei(c.OldPrice)} -> {Lei(c.NewPrice)}");
        AppendTextSection(text, NewListingsTitle, content.NewListings, baseUrl, l => l.ListingId,
            l => $"{l.Title}: {Lei(l.Price)}");
        AppendTextSection(text, LostOffersTitle, content.LostOffers, baseUrl, o => o.ListingId,
            o => $"{o.Title}: oferta ta de {Lei(o.Amount)} nu a fost acceptată");

        text.AppendLine();
        text.AppendLine(CultureInfo.InvariantCulture, $"Poți opri acest email din profil: {ProfileLink(baseUrl)}");
        return text.ToString();
    }

    public static string Html(WeeklyDigestContent content, string baseUrl)
    {
        var html = new StringBuilder();
        html.Append("<!DOCTYPE html><html lang=\"ro\"><head><meta charset=\"utf-8\"><title>")
            .Append(Subject)
            .Append("</title></head>")
            .Append("<body style=\"margin:0;padding:24px;background:#f5f5f7;font-family:Arial,Helvetica,sans-serif;color:#1d1d1f;\">")
            .Append("<div style=\"max-width:600px;margin:0 auto;background:#ffffff;border-radius:12px;padding:24px;\">")
            .Append("<h1 style=\"font-size:22px;margin:0 0 8px;\">CampusMarket</h1>")
            .Append(CultureInfo.InvariantCulture, $"<p style=\"margin:0 0 16px;\">Salut {Encode(content.MemberName)},</p>")
            .Append("<p style=\"margin:0 0 16px;\">Iată ce s-a întâmplat pe CampusMarket săptămâna aceasta.</p>");

        AppendHtmlSection(html, PriceChangesTitle, content.PriceChanges, baseUrl, c => c.ListingId, c => c.Title,
            c => $"<s>{Lei(c.OldPrice)}</s> &rarr; <strong>{Lei(c.NewPrice)}</strong>");
        AppendHtmlSection(html, NewListingsTitle, content.NewListings, baseUrl, l => l.ListingId, l => l.Title,
            l => $"<strong>{Lei(l.Price)}</strong>");
        AppendHtmlSection(html, LostOffersTitle, content.LostOffers, baseUrl, o => o.ListingId, o => o.Title,
            o => $"oferta ta de {Lei(o.Amount)} nu a fost acceptată");

        html.Append("<p style=\"margin:24px 0 0;font-size:12px;color:#6e6e73;\">Primești acest email pentru că ai activat rezumatul săptămânal. ")
            .Append(CultureInfo.InvariantCulture, $"<a href=\"{Encode(ProfileLink(baseUrl))}\" style=\"color:#6e6e73;\">Îl poți opri din profil</a>.</p>")
            .Append("</div></body></html>");
        return html.ToString();
    }

    private static void AppendTextSection<T>(
        StringBuilder text, string title, IReadOnlyList<T> items, string baseUrl,
        Func<T, Guid> listingId, Func<T, string> line)
    {
        if (items.Count == 0)
            return;

        text.AppendLine();
        text.AppendLine(title);
        foreach (var item in items.Take(MaxItemsPerSection))
            text.AppendLine(CultureInfo.InvariantCulture, $"- {line(item)} ({ListingLink(baseUrl, listingId(item))})");
        if (items.Count > MaxItemsPerSection)
            text.AppendLine(CultureInfo.InvariantCulture, $"- și încă {items.Count - MaxItemsPerSection}");
    }

    // detail returns HTML that is already safe (prices and fixed text only).
    private static void AppendHtmlSection<T>(
        StringBuilder html, string title, IReadOnlyList<T> items, string baseUrl,
        Func<T, Guid> listingId, Func<T, string> itemTitle, Func<T, string> detail)
    {
        if (items.Count == 0)
            return;

        html.Append(CultureInfo.InvariantCulture, $"<h2 style=\"font-size:17px;margin:24px 0 8px;\">{title}</h2>")
            .Append("<ul style=\"margin:0;padding-left:20px;\">");
        foreach (var item in items.Take(MaxItemsPerSection))
            html.Append(CultureInfo.InvariantCulture,
                $"<li style=\"margin:0 0 6px;\"><a href=\"{Encode(ListingLink(baseUrl, listingId(item)))}\" style=\"color:#0071e3;\">{Encode(itemTitle(item))}</a>: {detail(item)}</li>");
        if (items.Count > MaxItemsPerSection)
            html.Append(CultureInfo.InvariantCulture, $"<li style=\"margin:0 0 6px;\">și încă {items.Count - MaxItemsPerSection}</li>");
        html.Append("</ul>");
    }

    internal static string Lei(decimal amount) =>
        amount.ToString("0.##", CultureInfo.InvariantCulture) + " lei";

    private static string ListingLink(string baseUrl, Guid listingId) => $"{baseUrl.TrimEnd('/')}/listings/{listingId}";

    private static string ProfileLink(string baseUrl) => $"{baseUrl.TrimEnd('/')}/profile";

    private static string Encode(string value) => WebUtility.HtmlEncode(value);
}
