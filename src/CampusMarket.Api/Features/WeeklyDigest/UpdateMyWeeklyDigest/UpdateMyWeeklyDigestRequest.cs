namespace CampusMarket.Api.Features.WeeklyDigest.UpdateMyWeeklyDigest;

// PUT /api/v1/members/me/weekly-digest. No password: the digest only sends the member's own activity to their own email.
public sealed record UpdateMyWeeklyDigestRequest(bool Enabled);
