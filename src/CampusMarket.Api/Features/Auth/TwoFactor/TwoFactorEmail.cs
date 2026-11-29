namespace CampusMarket.Api.Features.Auth.TwoFactor;

// Shared by the login handler (first code) and the resend handler (new code).
// The plain code is not logged: it only shows up in the email body here, so the
// transport (Brevo/SMTP) is the only place it exists after the request ends.
internal static class TwoFactorEmail
{
    public const string Subject = "Your CampusMarket sign-in code";

    public static string Body(string memberName, string plainCode) =>
        $"Hello {memberName},{System.Environment.NewLine}{System.Environment.NewLine}" +
        $"Use this code to finish signing in to CampusMarket: {plainCode}{System.Environment.NewLine}" +
        $"The code is valid for 10 minutes and can be used only once.{System.Environment.NewLine}{System.Environment.NewLine}" +
        "If you did not try to sign in, ignore this email and change your password.";
}
