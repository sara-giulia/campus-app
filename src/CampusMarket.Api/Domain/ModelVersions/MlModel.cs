namespace CampusMarket.Api.Domain.ModelVersions;

// The ML models that have versions (they can be retrained from the moderators' decisions and rolled back).
// Stored by name (string); an existing name must never be renamed.
public enum MlModel
{
    Category,
    Spam
}

public static class MlModels
{
    /// <summary>
    /// The model with this exact name (case-insensitive), or null. Numbers ("0") and lists are refused,
    /// unlike Enum.TryParse, so a route like /models/1/versions is a 404 and not the Spam model.
    /// </summary>
    public static MlModel? Parse(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        var trimmed = value.Trim();
        foreach (var model in Enum.GetValues<MlModel>())
        {
            if (string.Equals(model.ToString(), trimmed, StringComparison.OrdinalIgnoreCase))
                return model;
        }

        return null;
    }
}
