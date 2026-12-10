using System.Text.Json;

namespace CampusMarket.Api.Common.Validation;

// Collects the errors of IValidatable.Validate(). Field names are converted to camelCase so the keys
// match the JSON property names the client sent (Title -> title).
public sealed class ValidationErrors
{
    private readonly Dictionary<string, string[]> _errors = new();

    /// <summary>
    /// True when at least one error was added.
    /// </summary>
    public bool HasErrors => _errors.Count > 0;

    /// <summary>
    /// Adds <paramref name="errorMessage"/> under the camelCase form of <paramref name="field"/>; several
    /// messages for the same field accumulate. Throws when <paramref name="field"/> is null or empty.
    /// </summary>
    public void Add(string field, string errorMessage)
    {
        ArgumentException.ThrowIfNullOrEmpty(field);

        var key = JsonNamingPolicy.CamelCase.ConvertName(field);

        if (_errors.TryGetValue(key, out var existing))
            _errors[key] = [.. existing, errorMessage];
        else
            _errors[key] = [errorMessage];
    }

    /// <summary>
    /// A copy of the errors, so later calls to <see cref="Add"/> do not change it.
    /// </summary>
    public Dictionary<string, string[]> ToDictionary() => new(_errors);
}
