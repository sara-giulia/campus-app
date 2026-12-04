using System.Net;
using System.Security.Claims;
using System.Text;
using CampusMarket.Api.Common.Auth;
using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Images;
using CampusMarket.Api.Domain.Common;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CampusMarket.Api.Features.Listings.GetListingShare;

// GET and HEAD (some link checkers ask with HEAD first). HTML page scraped by WhatsApp and Facebook to show the preview of a listing (cover image, title and
// price). A human visitor sees the same page but is sent on to the SPA by a meta-refresh; the og: tags
// stay in the <head> so the social preview keeps working.
public static class GetListingOgEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapMethods("/{id:guid}/og", [HttpMethods.Get, HttpMethods.Head], Handle)
            .WithName("GetListingOg");
    }

    private static async Task<Results<ContentHttpResult, NotFound<Error>>> Handle(
        [AsParameters] GetListingShareRequest request,
        ClaimsPrincipal user,
        IQueryHandler<GetListingShareQuery, GetListingShareResponse> handler,
        CancellationToken ct)
    {
        var result = await handler.HandleAsync(
            new GetListingShareQuery(request.Id, user.GetMemberIdOrNull(), user.IsAdmin()), ct);

        if (result.IsFailure)
            return TypedResults.NotFound(result.Error);

        var html = Render(result.Value);
        return TypedResults.Text(html, "text/html; charset=utf-8");
    }

    // Keeps Sonar happy: every piece that comes from a listing (title, description, URLs) is HTML-encoded
    // before it is written out, so a crafted title cannot escape an attribute and inject script.
    internal static string Render(GetListingShareResponse share)
    {
        var title = WebUtility.HtmlEncode(share.Title);
        var canonical = WebUtility.HtmlEncode(share.CanonicalUrl);
        var description = WebUtility.HtmlEncode(share.Description ?? share.Title);
        // Null for a draft saved without a price (only its seller or an Admin gets here): no price tags then.
        var price = share.Price?.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
        var image = share.ImageUrl is null ? null : WebUtility.HtmlEncode(share.ImageUrl);

        var sb = new StringBuilder(1024);
        sb.Append("<!DOCTYPE html>");
        sb.Append("<html lang=\"ro\"><head>");
        sb.Append("<meta charset=\"utf-8\" />");
        sb.Append("<meta name=\"viewport\" content=\"width=device-width,initial-scale=1\" />");
        sb.Append("<title>").Append(title).Append("</title>");
        sb.Append("<meta property=\"og:type\" content=\"product\" />");
        sb.Append("<meta property=\"og:title\" content=\"").Append(title).Append("\" />");
        sb.Append("<meta property=\"og:description\" content=\"").Append(description).Append("\" />");
        sb.Append("<meta property=\"og:url\" content=\"").Append(canonical).Append("\" />");
        if (image is not null)
        {
            sb.Append("<meta property=\"og:image\" content=\"").Append(image).Append("\" />");
            sb.Append("<meta property=\"og:image:width\" content=\"").Append(IShareImageRenderer.Width).Append("\" />");
            sb.Append("<meta property=\"og:image:height\" content=\"").Append(IShareImageRenderer.Height).Append("\" />");
        }
        if (price is not null)
        {
            sb.Append("<meta property=\"og:price:amount\" content=\"").Append(price).Append("\" />");
            sb.Append("<meta property=\"og:price:currency\" content=\"RON\" />");
        }
        sb.Append("<meta name=\"twitter:card\" content=\"summary_large_image\" />");
        sb.Append("<meta name=\"twitter:title\" content=\"").Append(title).Append("\" />");
        sb.Append("<meta name=\"twitter:description\" content=\"").Append(description).Append("\" />");
        if (image is not null)
            sb.Append("<meta name=\"twitter:image\" content=\"").Append(image).Append("\" />");
        sb.Append("<link rel=\"canonical\" href=\"").Append(canonical).Append("\" />");
        sb.Append("<meta http-equiv=\"refresh\" content=\"0; url=").Append(canonical).Append("\" />");
        sb.Append("</head><body>");
        sb.Append("<p>Vezi anunțul: <a href=\"").Append(canonical).Append("\">").Append(title).Append("</a></p>");
        sb.Append("</body></html>");
        return sb.ToString();
    }
}
