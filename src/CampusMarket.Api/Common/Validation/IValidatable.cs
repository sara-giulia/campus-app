namespace CampusMarket.Api.Common.Validation;

// A request that can check its own shape (required fields, lengths, ranges) before it reaches a handler.
// ValidationFilter<TRequest> calls it; the domain stays the source of truth for business rules.
public interface IValidatable
{
    /// <summary>
    /// The validation errors keyed by camelCase field name; empty when the request is valid.
    /// </summary>
    Dictionary<string, string[]> Validate();
}
