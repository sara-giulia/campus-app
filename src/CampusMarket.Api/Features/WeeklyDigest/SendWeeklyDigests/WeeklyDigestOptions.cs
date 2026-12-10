namespace CampusMarket.Api.Features.WeeklyDigest.SendWeeklyDigests;

// How often WeeklyDigestService looks for members whose weekly digest is due. Each member still gets at most
// one digest a week (Member.DigestPeriod); the interval only decides how soon after the week ends it goes out.
public sealed class WeeklyDigestOptions
{
    public const string SectionName = "WeeklyDigest";

    public bool Enabled { get; set; } = true;

    public TimeSpan Interval { get; set; } = TimeSpan.FromHours(1);
}
