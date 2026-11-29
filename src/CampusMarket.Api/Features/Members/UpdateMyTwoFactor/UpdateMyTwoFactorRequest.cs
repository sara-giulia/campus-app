namespace CampusMarket.Api.Features.Members.UpdateMyTwoFactor;

// PUT /api/v1/members/me/two-factor. The current password is required so a stranger with a
// stolen access token still cannot turn 2FA off for the member.
public sealed record UpdateMyTwoFactorRequest(bool Enabled, string CurrentPassword);
