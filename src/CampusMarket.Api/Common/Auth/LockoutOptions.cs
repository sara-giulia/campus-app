namespace CampusMarket.Api.Common.Auth;

// Bound from "Auth:Lockout" and validated at startup. MaxFailedAttempts wrong passwords on the same account
// within FailureWindow lock it for LockoutDuration (see Member.RecordFailedLogin and LoginHandler).
public sealed class LockoutOptions
{
    public const string SectionName = "Auth:Lockout";

    public int MaxFailedAttempts { get; set; } = 5;
    public TimeSpan FailureWindow { get; set; } = TimeSpan.FromMinutes(15);
    public TimeSpan LockoutDuration { get; set; } = TimeSpan.FromMinutes(15);
}
