namespace CampusMarket.Api.Domain.ModelVersions;

// The decision thresholds chosen on validation data when a version is trained:
// Threshold for the Spam model, MinConfidence for the Category model. Null means "not set by the version":
// the API then uses appsettings (Ml:Spam:Threshold, Ml:Category:MinConfidence), as for the BuiltIn versions.
public sealed record ModelSettings(double? Threshold = null, double? MinConfidence = null)
{
    public static readonly ModelSettings None = new();

    public bool IsValid => IsProbability(Threshold) && IsProbability(MinConfidence);

    private static bool IsProbability(double? value) => value is null or (>= 0 and <= 1);
}
