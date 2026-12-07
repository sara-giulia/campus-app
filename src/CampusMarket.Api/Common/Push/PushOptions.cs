namespace CampusMarket.Api.Common.Push;

// The VAPID key pair of Web Push. Only from configuration or the Push__* environment variables, never a
// committed file. With any of the three empty the feature is off.
public sealed class PushOptions
{
    public const string SectionName = "Push";

    public string VapidPublicKey { get; set; } = string.Empty;
    public string VapidPrivateKey { get; set; } = string.Empty;

    // A "mailto:" address or an https URL the push service can contact.
    public string VapidSubject { get; set; } = string.Empty;

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(VapidPublicKey)
        && !string.IsNullOrWhiteSpace(VapidPrivateKey)
        && !string.IsNullOrWhiteSpace(VapidSubject);
}
