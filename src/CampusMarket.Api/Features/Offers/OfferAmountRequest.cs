using CampusMarket.Api.Common.Validation;

namespace CampusMarket.Api.Features.Offers;

// Body of POST /listings/{id}/offers and POST /offers/{id}/counter. A missing, zero or negative amount
// is refused by the ValidationFilter before the handler; the domain keeps its own amount rules.
public sealed record OfferAmountRequest(decimal? Amount) : IValidatable
{
    public Dictionary<string, string[]> Validate()
    {
        var errors = new ValidationErrors();

        if (Amount is not > 0)
            errors.Add(nameof(Amount), "The amount must be greater than 0.");

        return errors.ToDictionary();
    }
}
