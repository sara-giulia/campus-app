using System.Globalization;
using CampusMarket.Api.Domain.Members;

namespace CampusMarket.Api.Features.Moderation;

// The emails of SuspendMember and LiftSuspension: Romanian first, then English, in the same email.
// Nothing sensitive in them: no token, no link that logs in, no reporter and no report text; only the
// member's name, the end date and the reason the Admin wrote for this member.
internal static class SuspensionEmails
{
    public const string SuspendedSubject =
        "Contul tău CampusMarket a fost suspendat / Your CampusMarket account was suspended";

    public const string LiftedSubject =
        "Contul tău CampusMarket a fost reactivat / Your CampusMarket account was reactivated";

    private const string Separator = "----------";

    // The members are in Romania. Null when the server has no time zone data (a minimal container):
    // TryFindSystemTimeZoneById leaves the out value null when the zone is missing.
    internal static readonly TimeZoneInfo? RomaniaZone = FindRomaniaZone();

    // Called right after Member.Suspend succeeded, with the trimmed reason it stored.
    public static string SuspendedBody(Member member, string reason) =>
        SuspendedBody(member, reason, RomaniaZone);

    // zone null: the UTC time is shown, marked as such, rather than failing the email.
    internal static string SuspendedBody(Member member, string reason, TimeZoneInfo? zone)
    {
        var newLine = Environment.NewLine;

        string romanianText, englishText;
        if (member.SuspendedUntil is { } until)
        {
            var when = LocalTime(until, zone);
            romanianText =
                $"Salut {member.Name},{newLine}{newLine}" +
                $"Contul tău CampusMarket a fost suspendat până la {when} (ora României).{newLine}" +
                $"Motiv: {reason}{newLine}{newLine}" +
                $"Până atunci nu te poți autentifica, iar anunțurile tale nu sunt vizibile. " +
                $"Rezervările și ofertele în curs au fost anulate. După această dată contul și anunțurile revin automat.{newLine}" +
                "Dacă crezi că este o greșeală, contactează un administrator CampusMarket.";
            englishText =
                $"Hello {member.Name},{newLine}{newLine}" +
                $"Your CampusMarket account was suspended until {when} (Romania time).{newLine}" +
                $"Reason: {reason}{newLine}{newLine}" +
                $"Until then you cannot sign in and your listings are not visible. " +
                $"Your ongoing reservations and offers were cancelled. After this date your account and your listings come back automatically.{newLine}" +
                "If you think this is a mistake, contact a CampusMarket administrator.";
        }
        else
        {
            romanianText =
                $"Salut {member.Name},{newLine}{newLine}" +
                $"Contul tău CampusMarket a fost suspendat definitiv.{newLine}" +
                $"Motiv: {reason}{newLine}{newLine}" +
                $"Nu te mai poți autentifica, iar anunțurile tale nu mai sunt vizibile. " +
                $"Rezervările și ofertele în curs au fost anulate.{newLine}" +
                "Dacă crezi că este o greșeală, contactează un administrator CampusMarket.";
            englishText =
                $"Hello {member.Name},{newLine}{newLine}" +
                $"Your CampusMarket account was suspended permanently.{newLine}" +
                $"Reason: {reason}{newLine}{newLine}" +
                $"You can no longer sign in and your listings are no longer visible. " +
                $"Your ongoing reservations and offers were cancelled.{newLine}" +
                "If you think this is a mistake, contact a CampusMarket administrator.";
        }

        return $"{romanianText}{newLine}{newLine}{Separator}{newLine}{newLine}{englishText}{newLine}";
    }

    // myListingsLink: {Frontend:BaseUrl}/my/listings (a plain page link, it does not log in).
    public static string LiftedBody(Member member, string myListingsLink)
    {
        var newLine = Environment.NewLine;
        var romanianText =
            $"Salut {member.Name},{newLine}{newLine}" +
            $"Suspendarea contului tău CampusMarket a fost ridicată. Te poți autentifica din nou, " +
            $"iar anunțurile tale sunt din nou vizibile:{newLine}{myListingsLink}";
        var englishText =
            $"Hello {member.Name},{newLine}{newLine}" +
            $"The suspension of your CampusMarket account was lifted. You can sign in again " +
            $"and your listings are visible again:{newLine}{myListingsLink}";

        return $"{romanianText}{newLine}{newLine}{Separator}{newLine}{newLine}{englishText}{newLine}";
    }

    private static TimeZoneInfo? FindRomaniaZone()
    {
        TimeZoneInfo.TryFindSystemTimeZoneById("Europe/Bucharest", out var zone);
        return zone;
    }

    private static string LocalTime(DateTimeOffset moment, TimeZoneInfo? zone)
    {
        if (zone is not null)
            return TimeZoneInfo.ConvertTime(moment, zone).ToString("dd.MM.yyyy HH:mm", CultureInfo.InvariantCulture);

        return moment.UtcDateTime.ToString("dd.MM.yyyy HH:mm", CultureInfo.InvariantCulture) + " UTC";
    }
}
